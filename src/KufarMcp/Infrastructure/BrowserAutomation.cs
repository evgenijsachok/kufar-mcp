using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using ModelContextProtocol;

namespace KufarMcp.Infrastructure;

/// <summary>
/// Playwright over a persistent profile. Used only where the API is not enough:
/// interactive login and sending chat messages.
/// </summary>
public sealed class BrowserAutomation(SessionStore session)
{
    private const string Site = "https://www.kufar.by";

    // A persistent profile can be opened by one browser at a time.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Opens a visible browser at the login page and waits until the user signs in.
    /// The browser is started as a plain process and only observed over CDP: a Playwright-launched
    /// browser carries automation flags, and Google sign-in refuses those ("browser may not be secure").
    /// </summary>
    public async Task<SessionInfo> LoginAsync(TimeSpan timeout, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var exe = FindInstalledBrowser()
                ?? throw new McpException("Chrome or Edge not found. Install one, or set CHROME_PATH to the browser executable.");
            var port = FreePort();

            using var process = Process.Start(new ProcessStartInfo(exe)
            {
                ArgumentList =
                {
                    $"--user-data-dir={session.ProfileDir}",
                    $"--remote-debugging-port={port}",
                    "--no-first-run",
                    "--no-default-browser-check",
                    Site + "/login",
                },
                UseShellExecute = false,
            })!;

            using var playwright = await Playwright.CreateAsync();
            var browser = await ConnectOverCdpAsync(playwright, port, ct);
            try
            {
                var deadline = DateTimeOffset.UtcNow + timeout;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    ct.ThrowIfCancellationRequested();
                    foreach (var context in browser.Contexts)
                    {
                        if (await ReadJwtAsync(context) is not { } jwt) continue;
                        session.Save(jwt);
                        return session.Describe();
                    }
                    if (process.HasExited || !browser.IsConnected)
                        throw new McpException("The browser was closed before login finished.");
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                }
                throw new McpException($"Login was not completed within {timeout.TotalMinutes:0} minutes.");
            }
            finally
            {
                // Close the window so the profile is free for later headless use.
                if (!process.HasExited)
                {
                    process.CloseMainWindow();
                    if (!process.WaitForExit(5_000)) process.Kill(entireProcessTree: true);
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Types a message into the conversation in the web UI. Network and WebSocket traffic is recorded
    /// to the logs folder so the underlying API call can be identified and replace this later.
    /// </summary>
    public async Task<JsonObject> SendMessageAsync(string conversationId, string text, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            using var playwright = await Playwright.CreateAsync();
            var headless = Environment.GetEnvironmentVariable("KUFAR_MCP_HEADFUL") != "1";
            await using var context = await LaunchAsync(playwright, headless);
            if (await ReadJwtAsync(context) is { } jwt) session.Save(jwt);

            var page = context.Pages.FirstOrDefault() ?? await context.NewPageAsync();
            var traffic = new JsonArray();
            page.Request += (_, r) =>
            {
                if (r.Method != "GET" && r.Url.Contains("kufar", StringComparison.OrdinalIgnoreCase))
                    traffic.Add(new JsonObject { ["type"] = "http", ["method"] = r.Method, ["url"] = r.Url, ["body"] = r.PostData });
            };
            page.WebSocket += (_, ws) => ws.FrameSent += (_, f) =>
                traffic.Add(new JsonObject { ["type"] = "ws", ["url"] = ws.Url, ["frame"] = f.Text });

            await page.GotoAsync($"{Site}/account/messaging/{Uri.EscapeDataString(conversationId)}");
            if (page.Url.Contains("/login", StringComparison.OrdinalIgnoreCase))
                throw new McpException("Browser profile is not logged in. Call the `login` tool first.");

            var input = page.Locator("textarea, [contenteditable='true']").Last;
            await input.WaitForAsync(new() { Timeout = 20_000 });
            await input.FillAsync(text);
            await input.PressAsync("Enter");
            await page.WaitForTimeoutAsync(2_500);

            // Enter may only add a newline; fall back to an explicit send button.
            if (!string.IsNullOrEmpty(await input.InputValueOrTextAsync()))
            {
                var button = page.Locator("button[type='submit'], button[aria-label*='Отправ'], button[data-testid*='send']").Last;
                if (await button.CountAsync() > 0)
                {
                    await button.ClickAsync();
                    await page.WaitForTimeoutAsync(2_500);
                }
            }

            var logFile = Path.Combine(session.LogsDir, $"send-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            await File.WriteAllTextAsync(logFile, traffic.ToJsonString(Json.Indented), ct);

            return new JsonObject
            {
                ["input_cleared"] = string.IsNullOrEmpty(await input.InputValueOrTextAsync()),
                ["captured_requests"] = traffic.Count,
                ["traffic_log"] = logFile,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearProfileAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (Directory.Exists(session.ProfileDir)) Directory.Delete(session.ProfileDir, recursive: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<string?> ReadJwtAsync(IBrowserContext context)
    {
        var cookies = await context.CookiesAsync([Site]);
        return cookies.FirstOrDefault(c => c.Name == "k_jwt" && !string.IsNullOrEmpty(c.Value))?.Value;
    }

    private static async Task<IBrowser> ConnectOverCdpAsync(IPlaywright playwright, int port, CancellationToken ct)
    {
        // The debugging endpoint needs a moment after the process starts.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{port}");
            }
            catch (PlaywrightException) when (attempt < 30)
            {
                await Task.Delay(500, ct);
            }
        }
    }

    private static string? FindInstalledBrowser()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string?[] candidates =
        [
            Environment.GetEnvironmentVariable("CHROME_PATH"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(local, @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe"),
            "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
            "/usr/bin/google-chrome",
            "/usr/bin/chromium",
        ];
        return candidates.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    // Prefer an installed Chrome/Edge so no browser download is needed; fall back to Playwright's Chromium.
    private async Task<IBrowserContext> LaunchAsync(IPlaywright playwright, bool headless)
    {
        Exception? last = null;
        foreach (var channel in new[] { "chrome", "msedge", null })
        {
            try
            {
                return await playwright.Chromium.LaunchPersistentContextAsync(session.ProfileDir, new()
                {
                    Channel = channel,
                    Headless = headless,
                    Locale = "ru-RU",
                    ViewportSize = new() { Width = 1280, Height = 900 },
                    // Look like the regular browser that created the profile.
                    IgnoreDefaultArgs = ["--enable-automation"],
                    Args = ["--disable-blink-features=AutomationControlled"],
                });
            }
            catch (PlaywrightException e)
            {
                last = e;
            }
        }
        throw new McpException("Could not start a browser. Install Chrome or Edge, or run `KufarMcp install-browser`. " + last?.Message);
    }
}

internal static class LocatorExtensions
{
    public static async Task<string> InputValueOrTextAsync(this ILocator locator)
    {
        try { return await locator.InputValueAsync(new() { Timeout = 2_000 }); }
        catch (PlaywrightException) { return await locator.InnerTextAsync(new() { Timeout = 2_000 }); }
    }
}

using System.ComponentModel;
using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;
using ModelContextProtocol.Server;

namespace KufarMcp.Tools;

[McpServerToolType]
public static class SessionTools
{
    [McpServerTool(Name = "session_status", ReadOnly = true)]
    [Description("Whether the server is logged in to a Kufar account and when the session expires.")]
    public static string SessionStatus(SessionStore session) => Json.Out(Describe(session.Describe()));

    [McpServerTool(Name = "login", OpenWorld = true)]
    [Description("Opens a browser window on the user's computer at the Kufar login page. The USER signs in themselves; the tool waits and stores the session. Never ask the user for their password.")]
    public static async Task<string> Login(
        BrowserAutomation browser,
        [Description("How long to wait for the user to finish signing in, minutes.")] int timeoutMinutes = 5,
        CancellationToken ct = default) =>
        Json.Out(Describe(await browser.LoginAsync(TimeSpan.FromMinutes(Math.Clamp(timeoutMinutes, 1, 15)), ct)));

    [McpServerTool(Name = "logout", Destructive = true)]
    [Description("Forgets the stored Kufar session and browser profile on this computer.")]
    public static async Task<string> Logout(SessionStore session, BrowserAutomation browser)
    {
        session.Clear();
        await browser.ClearProfileAsync();
        return "Logged out: session and browser profile removed.";
    }

    private static JsonObject Describe(SessionInfo info) => new()
    {
        ["logged_in"] = info.LoggedIn,
        ["expires_at"] = info.ExpiresAt?.ToString("O"),
        ["account_id"] = info.AccountId,
        ["message"] = info.Message,
    };
}

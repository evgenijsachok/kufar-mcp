namespace KufarMcp.Infrastructure;

/// <summary>One-shot commands: `login`, `logout`, `status`, `install-browser`.</summary>
public static class Cli
{
    private static readonly string[] Commands = ["login", "logout", "status", "set-token", "install-browser"];

    public static bool IsCommand(string arg) => Commands.Contains(arg);

    public static async Task<int> RunAsync(string[] args)
    {
        var session = new SessionStore();
        var browser = new BrowserAutomation(session);

        switch (args[0])
        {
            case "login":
                Console.WriteLine("A browser window will open. Sign in to Kufar there; this waits up to 10 minutes.");
                Print(await browser.LoginAsync(TimeSpan.FromMinutes(10), CancellationToken.None));
                return 0;
            case "logout":
                session.Clear();
                await browser.ClearProfileAsync();
                Console.WriteLine("Session and browser profile removed.");
                return 0;
            case "status":
                Print(session.Describe());
                return 0;
            case "set-token":
                // Fallback when browser login is blocked: paste the k_jwt cookie value from DevTools.
                // Read from stdin by default so the token does not land in shell history.
                Console.Error.Write("Paste the k_jwt cookie value and press Enter: ");
                var jwt = (args.Length > 1 ? args[1] : Console.ReadLine())?.Trim();
                if (string.IsNullOrEmpty(jwt)) return 1;
                session.Save(jwt);
                Print(session.Describe());
                return 0;
            case "install-browser":
                // Only needed when neither Chrome nor Edge is installed.
                return Microsoft.Playwright.Program.Main(["install", "chromium"]);
            default:
                return 1;
        }
    }

    private static void Print(SessionInfo info) =>
        Console.WriteLine($"{info.Message} Account: {info.AccountId ?? "-"}. Expires: {info.ExpiresAt?.ToLocalTime().ToString() ?? "-"}.");
}

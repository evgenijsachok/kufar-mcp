using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KufarMcp.Infrastructure;

/// <summary>Persists the Kufar JWT and the browser profile under ~/.kufar-mcp (override with KUFAR_MCP_HOME).</summary>
public sealed class SessionStore
{
    public SessionStore()
    {
        HomeDir = Environment.GetEnvironmentVariable("KUFAR_MCP_HOME")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".kufar-mcp");
        Directory.CreateDirectory(HomeDir);
    }

    public string HomeDir { get; }
    public string ProfileDir => Path.Combine(HomeDir, "profile");
    public string LogsDir => Directory.CreateDirectory(Path.Combine(HomeDir, "logs")).FullName;
    private string SessionFile => Path.Combine(HomeDir, "session.json");

    public string? Jwt
    {
        get
        {
            if (!File.Exists(SessionFile)) return null;
            var node = JsonNode.Parse(File.ReadAllText(SessionFile));
            return node?["jwt"]?.GetValue<string>();
        }
    }

    public void Save(string jwt)
    {
        var json = new JsonObject { ["jwt"] = jwt, ["saved_at"] = DateTimeOffset.UtcNow.ToString("O") };
        File.WriteAllText(SessionFile, json.ToJsonString());
    }

    public void Clear()
    {
        if (File.Exists(SessionFile)) File.Delete(SessionFile);
    }

    public SessionInfo Describe()
    {
        var jwt = Jwt;
        if (string.IsNullOrEmpty(jwt)) return new(false, null, null, "Not logged in. Run the `login` tool or `KufarMcp login`.");

        var expires = ReadExpiry(jwt);
        var valid = expires is null || expires > DateTimeOffset.UtcNow;
        return new(valid, expires, ReadClaim(jwt, "account_id") ?? ReadClaim(jwt, "sub"),
            valid ? "Logged in." : "Session expired. Run `login` again.");
    }

    // JWT payload is unverified here: we only need exp/account for status, Kufar validates the token.
    private static JsonNode? Payload(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2) return null;
        var b64 = parts[1].Replace('-', '+').Replace('_', '/');
        b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
        try { return JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b64))); }
        catch (Exception e) when (e is FormatException or JsonException) { return null; }
    }

    private static DateTimeOffset? ReadExpiry(string jwt) =>
        Payload(jwt)?["exp"] is JsonValue v && v.TryGetValue<long>(out var exp) ? DateTimeOffset.FromUnixTimeSeconds(exp) : null;

    private static string? ReadClaim(string jwt, string name) => Payload(jwt)?[name]?.ToString();
}

public sealed record SessionInfo(bool LoggedIn, DateTimeOffset? ExpiresAt, string? AccountId, string Message);

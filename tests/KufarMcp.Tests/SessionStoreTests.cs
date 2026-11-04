using System.Text;
using KufarMcp.Infrastructure;

namespace KufarMcp.Tests;

// SessionStore reads KUFAR_MCP_HOME, so these tests share one class and run sequentially.
public sealed class SessionStoreTests : IDisposable
{
    private readonly string _home = Path.Combine(Path.GetTempPath(), "kufar-mcp-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string? _previousHome = Environment.GetEnvironmentVariable("KUFAR_MCP_HOME");

    public SessionStoreTests() => Environment.SetEnvironmentVariable("KUFAR_MCP_HOME", _home);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("KUFAR_MCP_HOME", _previousHome);
        if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true);
    }

    private static string Jwt(string payloadJson)
    {
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64("{\"alg\":\"none\"}")}.{B64(payloadJson)}.sig";
    }

    [Fact]
    public void Without_token_reports_not_logged_in()
    {
        var info = new SessionStore().Describe();

        Assert.False(info.LoggedIn);
        Assert.Contains("login", info.Message);
    }

    [Fact]
    public void Future_expiry_is_logged_in_and_survives_a_new_instance()
    {
        var exp = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds();
        new SessionStore().Save(Jwt($"{{\"exp\":{exp},\"account_id\":\"42\"}}"));

        var info = new SessionStore().Describe();

        Assert.True(info.LoggedIn);
        Assert.Equal(exp, info.ExpiresAt!.Value.ToUnixTimeSeconds());
        Assert.Equal("42", info.AccountId);
    }

    [Fact]
    public void Past_expiry_reports_expired()
    {
        var exp = DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds();
        var store = new SessionStore();
        store.Save(Jwt($"{{\"exp\":{exp}}}"));

        var info = store.Describe();

        Assert.False(info.LoggedIn);
        Assert.Contains("expired", info.Message);
    }

    [Fact]
    public void Unreadable_token_is_left_for_kufar_to_validate()
    {
        var store = new SessionStore();
        store.Save("not-a-jwt");

        var info = store.Describe();

        Assert.True(info.LoggedIn);
        Assert.Null(info.ExpiresAt);
    }

    [Fact]
    public void Clear_removes_the_session()
    {
        var store = new SessionStore();
        store.Save(Jwt("{}"));
        store.Clear();

        Assert.Null(store.Jwt);
    }
}

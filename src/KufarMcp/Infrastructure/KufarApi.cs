using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using ModelContextProtocol;

namespace KufarMcp.Infrastructure;

/// <summary>Thin client over api.kufar.by. Requests are serialized and spaced out to stay at "one person browsing" volume.</summary>
public sealed class KufarApi(SessionStore session)
{
    public const string BaseUrl = "https://api.kufar.by";
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(400);

    private readonly HttpClient _http = CreateClient();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _lastRequest = DateTimeOffset.MinValue;

    public Task<JsonNode?> GetAsync(string path, bool auth = false, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Get, path, null, auth, ct);

    public async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, bool auth, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path.StartsWith("http") ? path : BaseUrl + path);
        if (body is not null)
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        if (auth)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Jwt
                ?? throw new McpException("Not logged in to Kufar. Call the `login` tool first."));

        await _gate.WaitAsync(ct);
        try
        {
            var wait = _lastRequest + MinInterval - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);

            using var response = await _http.SendAsync(request, ct);
            _lastRequest = DateTimeOffset.UtcNow;
            var text = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden && auth)
                throw new McpException("Kufar rejected the session (401/403). Call the `login` tool to sign in again.");
            if (!response.IsSuccessStatusCode)
                throw new McpException($"Kufar API {method} {request.RequestUri!.AbsolutePath} failed: {(int)response.StatusCode} {Truncate(text, 400)}");

            return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static HttpClient CreateClient()
    {
        var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ru");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return http;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}

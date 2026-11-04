using System.ComponentModel;
using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;
using ModelContextProtocol.Server;

namespace KufarMcp.Tools;

[McpServerToolType]
public static class SavedSearchTools
{
    // The web bundle's default config says /saved-searches, but production serves /saved-search.
    private const string Base = "/saved-search/v2/accounts/searches";

    [McpServerTool(Name = "list_saved_searches", ReadOnly = true)]
    [Description("The user's saved searches (Сохранённые поиски) with ids, names, queries and new-item counters, plus whether any have new items.")]
    public static async Task<string> ListSavedSearches(
        KufarApi api,
        [Description("cursor from a previous call.")] string? cursor = null,
        CancellationToken ct = default)
    {
        var url = $"{Base}?limit=100" + (string.IsNullOrEmpty(cursor) ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
        var list = await api.GetAsync(url, auth: true, ct: ct);
        var summary = await api.GetAsync($"{Base}/has-new-items", auth: true, ct: ct);
        return Json.Out(new JsonObject
        {
            ["total_new_items"] = summary?["total_new_items"]?.DeepClone(),
            ["searches"] = AdMapper.Compact(list?["items"]),
            ["next_cursor"] = list?["cursor"]?.ToString() is { Length: > 0 } next ? next : null,
        });
    }

    [McpServerTool(Name = "get_saved_search_new_items", ReadOnly = true)]
    [Description("New ads that appeared for a saved search since the user last viewed it.")]
    public static async Task<string> GetSavedSearchNewItems(KufarApi api, string searchId, CancellationToken ct = default)
    {
        var node = await api.GetAsync($"{Base}/{Uri.EscapeDataString(searchId)}/new-items", auth: true, ct: ct);
        // Map to the same compact ad shape as search_ads when the payload carries ads.
        if (node?["ads"] is JsonArray ads)
            node["ads"] = new JsonArray([.. ads.OfType<JsonNode>().Select(a => (JsonNode)AdMapper.Summary(a))]);
        return Json.Out(AdMapper.Compact(node));
    }

    [McpServerTool(Name = "create_saved_search")]
    [Description("Saves a search to the user's account so Kufar tracks new ads for it. Uses the same filters as search_ads.")]
    public static async Task<string> CreateSavedSearch(
        KufarApi api,
        [Description("Display name for the saved search.")] string name,
        string? query = null,
        string? category = null,
        int? region = null,
        decimal? priceMin = null,
        decimal? priceMax = null,
        string? condition = null,
        int[]? areas = null,
        string? extraFilters = null,
        CancellationToken ct = default)
    {
        var filter = new SearchFilter(query, category, region, priceMin, priceMax, condition, null, extraFilters) { Areas = areas };
        var body = new JsonObject { ["query"] = filter.ToQueryString(), ["name"] = name };
        return Json.Out(await api.SendAsync(HttpMethod.Post, Base, body, auth: true, ct) ?? JsonValue.Create("ok"));
    }

    [McpServerTool(Name = "rename_saved_search", Idempotent = true)]
    [Description("Renames a saved search.")]
    public static async Task<string> RenameSavedSearch(KufarApi api, string searchId, string name, CancellationToken ct = default)
    {
        var body = new JsonObject { ["name"] = name };
        await api.SendAsync(HttpMethod.Post, $"{Base}/{Uri.EscapeDataString(searchId)}/name", body, auth: true, ct);
        return $"Saved search {searchId} renamed to '{name}'.";
    }

    [McpServerTool(Name = "delete_saved_search", Destructive = true)]
    [Description("Deletes a saved search. Requires confirm=true after the user agreed.")]
    public static async Task<string> DeleteSavedSearch(
        KufarApi api,
        string searchId,
        [Description("Must be true; set only after the user explicitly confirmed.")] bool confirm = false,
        CancellationToken ct = default)
    {
        if (!confirm) return $"Not done. Ask the user to confirm deleting saved search {searchId}, then call again with confirm=true.";
        await api.SendAsync(HttpMethod.Delete, $"{Base}/{Uri.EscapeDataString(searchId)}", null, auth: true, ct);
        return $"Saved search {searchId} deleted.";
    }
}

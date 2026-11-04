using System.ComponentModel;
using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace KufarMcp.Tools;

/// <summary>The account's own listings, as on https://www.kufar.by/account/my_ads/published.</summary>
[McpServerToolType]
public static class MyAdsTools
{
    // API status -> tab on the website.
    private static readonly Dictionary<string, string> Statuses = new()
    {
        ["active"] = "Активные",
        ["pending_slot"] = "Ждут оплаты",
        ["inactive"] = "На модерации",
        ["refused"] = "Отклоненные",
        ["deactivated"] = "Неактивные",
    };

    [McpServerTool(Name = "get_my_ads", ReadOnly = true)]
    [Description("""
        The logged-in user's own listings with statistics (views, phone reveals, favorites), publication and expiry dates, days left.
        status: active = Активные (default), pending_slot = Ждут оплаты, inactive = На модерации, refused = Отклоненные, deactivated = Неактивные.
        """)]
    public static async Task<string> GetMyAds(
        KufarApi api,
        string status = "active",
        [Description("Optional text to filter own ads by title.")] string? search = null,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        if (!Statuses.ContainsKey(status)) throw new McpException($"status must be one of: {string.Join(", ", Statuses.Keys)}.");

        var query = $"status={status}&limit={Math.Clamp(limit, 1, 100)}&offset={Math.Max(offset, 0)}&stats=1";
        if (!string.IsNullOrWhiteSpace(search)) query += "&mq=" + Uri.EscapeDataString(search.Trim());

        // The web app calls the v1 constant with /v1/ swapped for /v2/; v2 is the one that returns statistics.
        var node = await api.GetAsync($"/my-items-v2/v2/items?{query}", auth: true, ct: ct);
        return Json.Out(new JsonObject
        {
            ["status"] = status,
            ["total"] = int.TryParse(node?["total"]?.ToString(), out var total) ? total : null,
            ["ads"] = AccountMapper.Map(node?["ads"], AccountMapper.MyAd),
        });
    }

    [McpServerTool(Name = "get_my_ads_counts", ReadOnly = true)]
    [Description("Number of own listings in each tab: Активные, Ждут оплаты, На модерации, Отклоненные, Неактивные.")]
    public static async Task<string> GetMyAdsCounts(KufarApi api, CancellationToken ct = default)
    {
        var node = await api.GetAsync("/my-items-v2/v1/items/count", auth: true, ct: ct);
        var result = new JsonObject();
        foreach (var item in node as JsonArray ?? [])
        {
            var status = item?["status"]?.ToString() ?? "";
            result[Statuses.GetValueOrDefault(status, status)] = item?["value"]?.DeepClone();
        }
        return Json.Out(result);
    }

    [McpServerTool(Name = "prolong_my_ad", Idempotent = true)]
    [Description("Extends the publication period of one of the user's own ads (free 'продлить', only when can_prolong is true; not paid promotion). Requires confirm=true after the user agreed.")]
    public static async Task<string> ProlongMyAd(
        KufarApi api,
        long adId,
        [Description("Must be true; set only after the user explicitly confirmed.")] bool confirm = false,
        CancellationToken ct = default)
    {
        if (!confirm) return $"Not done. Ask the user to confirm prolonging ad {adId}, then call again with confirm=true.";
        return await ManageAsync(api, adId, "prolong", ct);
    }

    [McpServerTool(Name = "activate_my_ad")]
    [Description("Re-activates one of the user's deactivated ads (only when can_activate is true). Requires confirm=true after the user agreed.")]
    public static async Task<string> ActivateMyAd(
        KufarApi api,
        long adId,
        [Description("Must be true; set only after the user explicitly confirmed.")] bool confirm = false,
        CancellationToken ct = default)
    {
        if (!confirm) return $"Not done. Ask the user to confirm activating ad {adId}, then call again with confirm=true.";
        return await ManageAsync(api, adId, "activate", ct);
    }

    [McpServerTool(Name = "delete_my_ad", Destructive = true)]
    [Description("Permanently deletes one of the user's own ads (e.g. it was sold). Cannot be undone. Requires confirm=true after the user agreed.")]
    public static async Task<string> DeleteMyAd(
        KufarApi api,
        long adId,
        [Description("Must be true; set only after the user explicitly confirmed.")] bool confirm = false,
        CancellationToken ct = default)
    {
        if (!confirm) return $"Not done. Ask the user to confirm permanently deleting ad {adId}, then call again with confirm=true.";
        return await ManageAsync(api, adId, "delete", ct);
    }

    // The website calls these with PUT and no body.
    private static async Task<string> ManageAsync(KufarApi api, long adId, string action, CancellationToken ct)
    {
        var result = await api.SendAsync(HttpMethod.Put, $"/my-items-v2/v1/items/{adId}/{action}", null, auth: true, ct);
        return Json.Out(new JsonObject { ["ad_id"] = adId, ["action"] = action, ["result"] = result ?? JsonValue.Create("ok") });
    }
}

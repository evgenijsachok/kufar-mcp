using System.ComponentModel;
using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace KufarMcp.Tools;

[McpServerToolType]
public static class CatalogTools
{
    private const string SearchPath = "/search-api/v2/search/rendered-paginated";

    [McpServerTool(Name = "search_ads", ReadOnly = true, OpenWorld = true)]
    [Description("Search the public Kufar.by catalog. Prices are in BYN. Returns ads and a next_cursor for the following page.")]
    public static async Task<string> SearchAds(
        KufarApi api,
        [Description("Free-text query, e.g. 'iphone 13'.")] string? query = null,
        [Description("Category id from list_categories, e.g. '17010' for mobile phones.")] string? category = null,
        [Description("Region id from list_regions (7 = Минск).")] int? region = null,
        [Description("Minimum price, BYN.")] decimal? priceMin = null,
        [Description("Maximum price, BYN.")] decimal? priceMax = null,
        [Description("'new' or 'used'.")] string? condition = null,
        [Description("newest (default), price_asc or price_desc.")] string sort = "newest",
        [Description("Area/district ids from list_regions, e.g. [22, 23] for two Minsk districts.")] int[]? areas = null,
        [Description("'private' or 'company'.")] string? seller = null,
        [Description("Only ads with photos.")] bool photoOnly = false,
        [Description("Only ads with Kufar delivery.")] bool kufarDelivery = false,
        [Description("Only ads where exchange is possible.")] bool exchange = false,
        [Description("Raw extra Kufar filters copied from a kufar.by URL, e.g. 'phones_brand=5'.")] string? extraFilters = null,
        [Description("Page size, 1-50.")] int size = 20,
        [Description("next_cursor from a previous call.")] string? cursor = null,
        CancellationToken ct = default)
    {
        var filter = new SearchFilter(query, category, region, priceMin, priceMax, condition, sort, extraFilters)
        {
            Areas = areas,
            Seller = seller,
            PhotoOnly = photoOnly,
            KufarDelivery = kufarDelivery,
            Exchange = exchange,
        };
        var page = await SearchPageAsync(api, filter, size, cursor, ct);
        return Json.Out(new JsonObject
        {
            ["total"] = page.Total,
            ["ads"] = new JsonArray([.. page.Ads.Select(a => (JsonNode)AdMapper.Summary(a))]),
            ["next_cursor"] = page.NextCursor,
        });
    }

    [McpServerTool(Name = "get_ad", ReadOnly = true, OpenWorld = true)]
    [Description("Full details of one Kufar ad: description, all parameters, prices, photos, seller name.")]
    public static async Task<string> GetAd(
        KufarApi api,
        [Description("Ad id (the number in https://www.kufar.by/item/<id>).")] long adId,
        CancellationToken ct = default)
    {
        var node = await api.GetAsync($"/search-api/v2/item/{adId}/rendered?lang=ru", ct: ct);
        var ad = node?["result"] ?? throw new McpException($"Ad {adId} not found.");
        return Json.Out(AdMapper.Details(ad));
    }

    [McpServerTool(Name = "find_new_ads", ReadOnly = true, OpenWorld = true)]
    [Description("Ads matching the filters that were listed after a given time, newest first. Use it to watch a search for fresh listings.")]
    public static async Task<string> FindNewAds(
        KufarApi api,
        [Description("Only ads listed after this moment, ISO 8601 (e.g. 2026-11-04T08:00:00Z).")] DateTimeOffset since,
        string? query = null,
        string? category = null,
        int? region = null,
        decimal? priceMin = null,
        decimal? priceMax = null,
        string? condition = null,
        int[]? areas = null,
        string? seller = null,
        string? extraFilters = null,
        [Description("Stop after this many ads.")] int maxResults = 50,
        CancellationToken ct = default)
    {
        var filter = new SearchFilter(query, category, region, priceMin, priceMax, condition, "newest", extraFilters)
        {
            Areas = areas,
            Seller = seller,
        };
        var found = new JsonArray();
        string? cursor = null;

        // Results are sorted newest first, so stop at the first ad older than `since`.
        for (var pageNo = 0; pageNo < 10 && found.Count < maxResults; pageNo++)
        {
            var page = await SearchPageAsync(api, filter, 50, cursor, ct);
            var reachedOld = false;
            foreach (var ad in page.Ads)
            {
                // Paid "pole position" ads can sit on top out of order, so skip old ones instead of stopping on them.
                if (DateTimeOffset.TryParse(ad["list_time"]?.ToString(), out var listed) && listed <= since)
                {
                    if (ad["paid_services"]?["polepos"]?.GetValue<bool>() != true) reachedOld = true;
                    continue;
                }
                found.Add(AdMapper.Summary(ad));
                if (found.Count >= maxResults) break;
            }
            if (reachedOld || page.NextCursor is null) break;
            cursor = page.NextCursor;
        }

        return Json.Out(new JsonObject { ["since"] = since.ToString("O"), ["count"] = found.Count, ["ads"] = found });
    }

    [McpServerTool(Name = "list_categories", ReadOnly = true)]
    [Description("Kufar categories with ids for the `category` filter. Optionally filter by a name fragment.")]
    public static async Task<string> ListCategories(
        CategoryCatalog catalog,
        [Description("Case-insensitive name fragment, e.g. 'телефон'.")] string? search = null,
        CancellationToken ct = default)
    {
        var all = await catalog.GetAsync(ct);
        var hits = all.Where(c => string.IsNullOrWhiteSpace(search)
            || c.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || (c.ParentName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        return Json.Out(new JsonArray([.. hits.Select(c => (JsonNode)new JsonObject
        {
            ["id"] = c.Id,
            ["name"] = c.ParentName is null ? c.Name : $"{c.ParentName} / {c.Name}",
        })]));
    }

    [McpServerTool(Name = "list_regions", ReadOnly = true)]
    [Description("Region ids for the `region` filter and Minsk district ids for the `areas` filter.")]
    public static string ListRegions() => Json.Out(new JsonObject
    {
        ["regions"] = new JsonArray([.. CategoryCatalog.Regions.Select(r => (JsonNode)new JsonObject { ["id"] = r.Key, ["name"] = r.Value })]),
        ["minsk_districts"] = new JsonArray([.. CategoryCatalog.MinskDistricts.Select(r => (JsonNode)new JsonObject { ["id"] = r.Key, ["name"] = r.Value })]),
    });

    private static async Task<SearchPage> SearchPageAsync(KufarApi api, SearchFilter filter, int size, string? cursor, CancellationToken ct)
    {
        List<KeyValuePair<string, string>> paging = [new("lang", "ru"), new("size", Math.Clamp(size, 1, 50).ToString())];
        if (!string.IsNullOrEmpty(cursor)) paging.Add(new("cursor", cursor));

        var node = await api.GetAsync($"{SearchPath}?{filter.ToQueryString(paging)}", ct: ct);
        var next = (node?["pagination"]?["pages"] as JsonArray)?
            .FirstOrDefault(p => p?["label"]?.ToString() == "next")?["token"]?.ToString();
        return new(
            node?["total"]?.GetValue<int>() ?? 0,
            [.. (node?["ads"] as JsonArray ?? []).OfType<JsonNode>()],
            next);
    }

    private sealed record SearchPage(int Total, IReadOnlyList<JsonNode> Ads, string? NextCursor);
}

using System.Globalization;
using ModelContextProtocol;

namespace KufarMcp.Infrastructure;

/// <summary>Search filters in Kufar's own query-string vocabulary (same keys the website URL uses).</summary>
public sealed record SearchFilter(
    string? Query,
    string? Category,
    int? Region,
    decimal? PriceMin,
    decimal? PriceMax,
    string? Condition,
    string? Sort,
    string? ExtraFilters)
{
    /// <summary>Area (city/district) ids, e.g. Minsk districts from list_regions.</summary>
    public IReadOnlyList<int>? Areas { get; init; }
    public bool PhotoOnly { get; init; }
    /// <summary>"private" or "company".</summary>
    public string? Seller { get; init; }
    public bool KufarDelivery { get; init; }
    public bool Exchange { get; init; }

    public IEnumerable<KeyValuePair<string, string>> ToPairs()
    {
        if (!string.IsNullOrWhiteSpace(Query)) yield return new("query", Query.Trim());
        if (!string.IsNullOrWhiteSpace(Category)) yield return new("cat", Category.Trim());
        if (Region is { } r)
        {
            if (!CategoryCatalog.Regions.ContainsKey(r)) throw new McpException($"Unknown region {r}. Use list_regions.");
            yield return new("rgn", r.ToString(CultureInfo.InvariantCulture));
        }
        if (Areas is { Count: > 0 })
            yield return new("ar", Areas.Count == 1 ? Areas[0].ToString(CultureInfo.InvariantCulture) : "v.or:" + string.Join(",", Areas));
        if (PriceMin is not null || PriceMax is not null)
            yield return new("prc", $"r:{Minor(PriceMin) ?? "0"},{Minor(PriceMax) ?? "1000000000"}");
        if (Condition is not null)
            yield return new("cnd", Condition.ToLowerInvariant() switch
            {
                "used" => "1",
                "new" => "2",
                _ => throw new McpException("condition must be 'new' or 'used'."),
            });
        if (Seller is not null)
            yield return new("cmp", Seller.ToLowerInvariant() switch
            {
                "private" => "0",
                "company" => "1",
                _ => throw new McpException("seller must be 'private' or 'company'."),
            });
        if (PhotoOnly) yield return new("oph", "1");
        if (KufarDelivery) yield return new("dle", "1");
        if (Exchange) yield return new("pse", "1");
        if (Sort is not null)
            yield return new("sort", Sort.ToLowerInvariant() switch
            {
                "newest" => "lst.d",
                "price_asc" => "prc.a",
                "price_desc" => "prc.d",
                _ => throw new McpException("sort must be newest, price_asc or price_desc."),
            });

        // Raw pass-through for category-specific filters copied from a kufar.by URL, e.g. "phones_brand=5".
        if (!string.IsNullOrWhiteSpace(ExtraFilters))
            foreach (var part in ExtraFilters.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                yield return new(Uri.UnescapeDataString(kv[0]), kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "");
            }
    }

    public string ToQueryString(IEnumerable<KeyValuePair<string, string>>? extra = null) =>
        string.Join("&", ToPairs().Concat(extra ?? []).Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));

    // Kufar price filters are in kopecks.
    private static string? Minor(decimal? byn) => byn is { } v ? ((long)(v * 100)).ToString(CultureInfo.InvariantCulture) : null;
}

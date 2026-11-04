using System.Globalization;
using System.Text.Json.Nodes;

namespace KufarMcp.Infrastructure;

/// <summary>Shrinks Kufar ad payloads to the fields worth showing a model.</summary>
public static class AdMapper
{
    public static JsonObject Summary(JsonNode ad)
    {
        var p = Parameters(ad);
        return new JsonObject
        {
            ["id"] = ad["ad_id"]?.DeepClone(),
            ["title"] = ad["subject"]?.DeepClone(),
            ["price_byn"] = Money(ad["price_byn"]),
            ["price_usd"] = Money(ad["price_usd"]),
            ["region"] = p["Регион"]?.DeepClone(),
            ["city"] = p["Город / Район"]?.DeepClone(),
            ["condition"] = p["Состояние"]?.DeepClone(),
            ["category"] = p["Подкатегория"]?.DeepClone(),
            ["listed_at"] = ad["list_time"]?.DeepClone(),
            ["company"] = ad["company_ad"]?.DeepClone(),
            ["link"] = ad["ad_link"]?.DeepClone(),
            ["image"] = Images(ad).FirstOrDefault(),
        };
    }

    public static JsonObject Details(JsonNode ad)
    {
        var result = Summary(ad);
        result["description"] = ad["body"]?.DeepClone();
        result["seller"] = ad["account_parameters"]?.AsArray()
            .FirstOrDefault(x => x?["p"]?.ToString() == "name")?["v"]?.DeepClone();
        result["parameters"] = Parameters(ad);
        result["images"] = new JsonArray([.. Images(ad).Select(i => (JsonNode?)i)]);
        return result;
    }

    /// <summary>
    /// Generic compaction for payloads whose schema we only partly know (my ads, chats):
    /// keeps every field but collapses images and parameter lists, and drops nulls.
    /// </summary>
    public static JsonNode? Compact(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                var result = new JsonObject();
                foreach (var (key, value) in obj)
                {
                    if (value is null) continue;
                    result[key] = key switch
                    {
                        "images" => Images(obj).FirstOrDefault() is { } img ? img : null,
                        "ad_parameters" => Parameters(obj),
                        "account_parameters" or "paid_services" or "calculator" => null,
                        _ => Compact(value),
                    };
                    if (result[key] is null) result.Remove(key);
                }
                return result;
            case JsonArray arr:
                return new JsonArray([.. arr.Select(Compact)]);
            default:
                return node?.DeepClone();
        }
    }

    /// <summary>Kufar ad parameters as {label: value}, e.g. {"Состояние": "Б/у"}.</summary>
    public static JsonObject Parameters(JsonNode ad)
    {
        var result = new JsonObject();
        if (ad["ad_parameters"] is not JsonArray list) return result;
        foreach (var item in list)
        {
            var label = item?["pl"]?.ToString();
            if (string.IsNullOrEmpty(label) || result.ContainsKey(label)) continue;
            var value = item!["vl"] switch
            {
                JsonArray a => string.Join(", ", a.Select(x => x?.ToString())),
                { } v when !string.IsNullOrEmpty(v.ToString()) => v.ToString(),
                _ => item["v"]?.ToString(),
            };
            result[label] = value;
        }
        return result;
    }

    // Two storages exist: yams (by image id) and rms (by path).
    private static IEnumerable<string> Images(JsonNode ad) =>
        (ad["images"] as JsonArray ?? []).OfType<JsonNode>().Select(i =>
        {
            var id = i["id"]?.ToString();
            if (i["yams_storage"]?.GetValue<bool>() == true && id is { Length: > 2 })
                return $"https://yams.kufar.by/api/v1/kufar-ads/images/{id[..2]}/{id}.jpg?rule=gallery";
            var path = i["path"]?.ToString();
            return string.IsNullOrEmpty(path) ? null : $"https://{i["media_storage"]?.ToString() ?? "rms"}.kufar.by/v1/gallery/{path}";
        }).OfType<string>();

    // Kufar sends prices as strings in minor units ("27000" = 270.00); 0 means "price on request".
    private static JsonNode? Money(JsonNode? raw) =>
        decimal.TryParse(raw?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var minor) && minor > 0
            ? JsonValue.Create(minor / 100m)
            : null;
}

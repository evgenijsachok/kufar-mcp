using System.Globalization;
using System.Text.Json.Nodes;

namespace KufarMcp.Infrastructure;

/// <summary>Maps authenticated payloads (own ads, chat) to compact shapes. Contact data (email, phone) is left out on purpose.</summary>
public static class AccountMapper
{
    public static JsonObject MyAd(JsonNode ad)
    {
        var id = ad["ad_id"]?.GetValue<long>();
        var stats = ad["statistics"];
        var perms = ad["permissions"];
        return new JsonObject
        {
            ["id"] = id,
            ["title"] = Str(ad["subject"]),
            ["status"] = Str(ad["ad_status"]),
            // In this endpoint only price_byn is in kopecks; usd/eur are whole units.
            ["price_byn"] = Minor(ad["price_byn"]),
            ["price_usd"] = Number(ad["price_usd"]),
            ["category"] = $"{Str(ad["category_parent_name"])} / {Str(ad["category_name"])}",
            ["region"] = Str(ad["region_name"]),
            ["published_at"] = Str(ad["date"]),
            ["expires_at"] = Str(ad["date_expired"]),
            ["days_left"] = Number(ad["days_remain"]),
            ["stats"] = new JsonObject
            {
                ["views"] = stats?["view"]?.DeepClone(),
                ["phone_reveals"] = stats?["phone"]?.DeepClone(),
                ["emails"] = stats?["mail"]?.DeepClone(),
                ["favorites"] = stats?["favorite"]?.DeepClone(),
            },
            ["bumped"] = ad["flags"]?["bumped"]?.DeepClone(),
            ["delivery_enabled"] = ad["flags"]?["delivery_enabled"]?.DeepClone(),
            ["can_prolong"] = perms?["prolong_perm"]?.DeepClone(),
            ["can_activate"] = perms?["activate_perm"]?.DeepClone(),
            ["can_delete"] = perms?["delete_perm"]?.DeepClone(),
            ["photos"] = (ad["thumbs"] as JsonArray)?.Count ?? 0,
            ["link"] = id is null ? null : $"https://www.kufar.by/item/{id}",
        };
    }

    public static JsonObject Conversation(JsonNode c)
    {
        var ad = c["ad_info"];
        var last = c["last_message"];
        return new JsonObject
        {
            ["id"] = Str(c["conversation_id"]),
            ["ad"] = ad is null ? null : new JsonObject
            {
                ["id"] = ad["id"]?.DeepClone(),
                ["title"] = Str(ad["subject"]),
                ["price_byn"] = Minor(ad["price_byn"]),
                ["status"] = Str(ad["status"]),
                ["link"] = Str(ad["link"]),
            },
            ["participant"] = Str(c["participant_info"]?["name"]),
            ["unseen"] = c["unseen"]?.DeepClone(),
            ["messages_total"] = c["total_messages_count"]?.DeepClone(),
            ["last_message"] = last is null ? null : new JsonObject
            {
                ["text"] = Str(last["preview"]),
                ["mine"] = last["is_mine"]?.DeepClone(),
                ["read"] = last["read"]?.DeepClone(),
                ["at"] = Str(last["timestamp"]),
            },
            ["blocked"] = c["is_blocked"]?.DeepClone(),
            ["updated_at"] = Str(c["updated_at"]),
        };
    }

    public static JsonObject Message(JsonNode m)
    {
        var result = new JsonObject
        {
            ["id"] = Str(m["message_id"]),
            ["mine"] = m["is_mine"]?.DeepClone(),
            ["type"] = Str(m["type"]),
            ["text"] = Str(m["text"]),
            ["read"] = m["read"]?.DeepClone(),
            ["at"] = Str(m["created_at"]),
        };
        if (m["deleted"]?.GetValue<bool>() == true) result["deleted"] = true;
        return result;
    }

    public static JsonArray Map(JsonNode? list, Func<JsonNode, JsonObject> map) =>
        new([.. (list as JsonArray ?? []).OfType<JsonNode>().Select(x => (JsonNode)map(x))]);

    private static string? Str(JsonNode? n) => n?.ToString() is { Length: > 0 } s ? s : null;

    private static JsonNode? Number(JsonNode? n) =>
        decimal.TryParse(n?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? JsonValue.Create(v) : null;

    private static JsonNode? Minor(JsonNode? n) =>
        decimal.TryParse(n?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) && v > 0 ? JsonValue.Create(v / 100m) : null;
}

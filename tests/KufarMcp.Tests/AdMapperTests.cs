using System.Text.Json.Nodes;
using KufarMcp.Infrastructure;

namespace KufarMcp.Tests;

public class AdMapperTests
{
    private readonly JsonNode _ad = Fixture.Load("search-ad.json");

    [Fact]
    public void Summary_converts_search_prices_from_kopecks()
    {
        var summary = AdMapper.Summary(_ad);

        // Search API: every currency is in minor units.
        Assert.Equal(270m, summary["price_byn"]!.GetValue<decimal>());
        Assert.Equal(90.67m, summary["price_usd"]!.GetValue<decimal>());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("n/a")]
    public void Zero_or_missing_price_means_price_on_request(string raw)
    {
        var ad = _ad.DeepClone();
        ad["price_byn"] = raw;

        Assert.Null(AdMapper.Summary(ad)["price_byn"]);
    }

    [Fact]
    public void Summary_reads_location_condition_and_category_from_parameters()
    {
        var summary = AdMapper.Summary(_ad);

        Assert.Equal(1000000001, summary["id"]!.GetValue<long>());
        Assert.Equal("iPhone X", summary["title"]!.ToString());
        Assert.Equal("Минск", summary["region"]!.ToString());
        Assert.Equal("Октябрьский", summary["city"]!.ToString());
        Assert.Equal("Б/у", summary["condition"]!.ToString());
        Assert.Equal("Мобильные телефоны", summary["category"]!.ToString());
        Assert.Equal("https://www.kufar.by/item/1000000001", summary["link"]!.ToString());
    }

    [Fact]
    public void Summary_does_not_expose_the_obfuscated_account_id()
    {
        // account_id changes between responses, so it is useless as a seller id.
        var json = AdMapper.Summary(_ad).ToJsonString();
        Assert.DoesNotContain("O_obfuscated_token", json);
    }

    [Fact]
    public void Image_urls_cover_rms_and_yams_storage()
    {
        var images = AdMapper.Details(_ad)["images"]!.AsArray().Select(i => i!.ToString()).ToList();

        Assert.Equal(
        [
            "https://rms.kufar.by/v1/gallery/adim1/aaaa-1111.jpg",
            "https://yams.kufar.by/api/v1/kufar-ads/images/12/1234567890.jpg?rule=gallery",
        ], images);
        Assert.Equal(images[0], AdMapper.Summary(_ad)["image"]!.ToString());
    }

    [Fact]
    public void Parameters_join_multi_values_and_fall_back_to_raw_value()
    {
        var p = AdMapper.Parameters(_ad);

        Assert.Equal("Apple", p["Производитель"]!.ToString());
        Assert.Equal("Чёрный, Серый", p["Цвет"]!.ToString());
        Assert.Equal("true", p["Товары с Куфар Доставкой"]!.ToString());
    }

    [Fact]
    public void Details_add_description_and_seller_name()
    {
        var details = AdMapper.Details(_ad);

        Assert.Equal("Есть мелкие царапины, всё работает.", details["description"]!.ToString());
        Assert.Equal("Продавец", details["seller"]!.ToString());
    }

    [Fact]
    public void Compact_drops_noise_and_nulls_but_keeps_unknown_fields()
    {
        var compact = AdMapper.Compact(_ad)!.AsObject();

        Assert.False(compact.ContainsKey("account_parameters"));
        Assert.False(compact.ContainsKey("paid_services"));
        Assert.False(compact.ContainsKey("calculator"));
        Assert.Equal("https://rms.kufar.by/v1/gallery/adim1/aaaa-1111.jpg", compact["images"]!.ToString());
        Assert.Equal("Мобильные телефоны", compact["ad_parameters"]!["Подкатегория"]!.ToString());
        Assert.Equal("BYR", compact["currency"]!.ToString());
    }

    [Fact]
    public void Compact_handles_arrays_and_null_input()
    {
        Assert.Null(AdMapper.Compact(null));

        var array = AdMapper.Compact(new JsonArray(new JsonObject { ["a"] = null, ["b"] = 1 }))!.AsArray();
        Assert.False(array[0]!.AsObject().ContainsKey("a"));
        Assert.Equal(1, array[0]!["b"]!.GetValue<int>());
    }
}

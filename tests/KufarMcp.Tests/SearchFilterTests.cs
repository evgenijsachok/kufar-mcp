using KufarMcp.Infrastructure;
using ModelContextProtocol;

namespace KufarMcp.Tests;

public class SearchFilterTests
{
    private static SearchFilter Empty => new(null, null, null, null, null, null, null, null);

    private static Dictionary<string, string> Pairs(SearchFilter f) => f.ToPairs().ToDictionary(p => p.Key, p => p.Value);

    [Fact]
    public void Empty_filter_produces_no_parameters() =>
        Assert.Empty(Empty.ToPairs());

    [Fact]
    public void Maps_basic_filters_to_kufar_keys()
    {
        var pairs = Pairs(new SearchFilter(" iphone 13 ", "17010", 7, null, null, "used", "newest", null));

        Assert.Equal("iphone 13", pairs["query"]);
        Assert.Equal("17010", pairs["cat"]);
        Assert.Equal("7", pairs["rgn"]);
        Assert.Equal("1", pairs["cnd"]);
        Assert.Equal("lst.d", pairs["sort"]);
    }

    [Theory]
    [InlineData(100d, 500d, "r:10000,50000")]
    [InlineData(99.99d, null, "r:9999,1000000000")]
    [InlineData(null, 250d, "r:0,25000")]
    public void Price_range_is_sent_in_kopecks(double? min, double? max, string expected)
    {
        var filter = Empty with { PriceMin = (decimal?)min, PriceMax = (decimal?)max };
        Assert.Equal(expected, Pairs(filter)["prc"]);
    }

    [Theory]
    [InlineData(new[] { 22 }, "22")]
    [InlineData(new[] { 22, 23, 30 }, "v.or:22,23,30")]
    public void Areas_use_plain_id_or_v_or_list(int[] areas, string expected) =>
        Assert.Equal(expected, Pairs(Empty with { Areas = areas })["ar"]);

    [Fact]
    public void Empty_area_list_is_ignored() =>
        Assert.DoesNotContain("ar", Pairs(Empty with { Areas = [] }).Keys);

    [Theory]
    [InlineData("new", "2")]
    [InlineData("USED", "1")]
    public void Condition_is_case_insensitive(string condition, string expected) =>
        Assert.Equal(expected, Pairs(Empty with { Condition = condition })["cnd"]);

    [Theory]
    [InlineData("private", "0")]
    [InlineData("company", "1")]
    public void Seller_maps_to_cmp(string seller, string expected) =>
        Assert.Equal(expected, Pairs(Empty with { Seller = seller })["cmp"]);

    [Theory]
    [InlineData("price_asc", "prc.a")]
    [InlineData("price_desc", "prc.d")]
    public void Sort_maps_to_kufar_codes(string sort, string expected) =>
        Assert.Equal(expected, Pairs(Empty with { Sort = sort })["sort"]);

    [Fact]
    public void Boolean_flags_are_sent_only_when_set()
    {
        var on = Pairs(Empty with { PhotoOnly = true, KufarDelivery = true, Exchange = true });
        Assert.Equal("1", on["oph"]);
        Assert.Equal("1", on["dle"]);
        Assert.Equal("1", on["pse"]);

        var off = Pairs(Empty);
        Assert.DoesNotContain("oph", off.Keys);
        Assert.DoesNotContain("dle", off.Keys);
        Assert.DoesNotContain("pse", off.Keys);
    }

    [Fact]
    public void Extra_filters_are_parsed_and_unescaped()
    {
        var pairs = Pairs(Empty with { ExtraFilters = "?phones_brand=5&name=%D0%B0%20b&flag" });

        Assert.Equal("5", pairs["phones_brand"]);
        Assert.Equal("а b", pairs["name"]);
        Assert.Equal("", pairs["flag"]);
    }

    [Fact]
    public void Query_string_is_escaped_and_includes_extra_pairs()
    {
        var qs = new SearchFilter("велосипед & шлем", null, null, null, null, null, null, null)
            .ToQueryString([new("size", "20")]);

        Assert.Equal("query=%D0%B2%D0%B5%D0%BB%D0%BE%D1%81%D0%B8%D0%BF%D0%B5%D0%B4%20%26%20%D1%88%D0%BB%D0%B5%D0%BC&size=20", qs);
    }

    [Fact]
    public void Saved_search_query_has_kufar_shape() =>
        Assert.Equal("query=iphone&cat=17010&rgn=7", new SearchFilter("iphone", "17010", 7, null, null, null, null, null).ToQueryString());

    [Theory]
    [InlineData(nameof(SearchFilter.Region))]
    [InlineData(nameof(SearchFilter.Condition))]
    [InlineData(nameof(SearchFilter.Seller))]
    [InlineData(nameof(SearchFilter.Sort))]
    public void Invalid_values_are_rejected_with_mcp_error(string field)
    {
        var filter = field switch
        {
            nameof(SearchFilter.Region) => Empty with { Region = 8 },
            nameof(SearchFilter.Condition) => Empty with { Condition = "broken" },
            nameof(SearchFilter.Seller) => Empty with { Seller = "dealer" },
            _ => Empty with { Sort = "random" },
        };

        Assert.Throws<McpException>(() => filter.ToPairs().ToList());
    }
}

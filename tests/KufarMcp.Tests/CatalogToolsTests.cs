using System.Text.Json.Nodes;
using KufarMcp.Tools;

namespace KufarMcp.Tests;

public class CatalogToolsTests
{
    [Fact]
    public void List_regions_returns_regions_and_minsk_districts_with_readable_cyrillic()
    {
        var json = CatalogTools.ListRegions();
        var node = JsonNode.Parse(json)!;

        Assert.Equal(7, node["regions"]!.AsArray().Count);
        Assert.Equal(9, node["minsk_districts"]!.AsArray().Count);
        Assert.Contains("\"Минск\"", json);
        Assert.DoesNotContain("\\u", json);
    }
}

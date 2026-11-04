using System.Text.Json.Nodes;

namespace KufarMcp.Infrastructure;

public sealed record Category(string Id, string Name, string? ParentId, string? ParentName);

/// <summary>Kufar category tree, fetched once per process.</summary>
public sealed class CategoryCatalog(KufarApi api)
{
    private IReadOnlyList<Category>? _categories;

    public static readonly IReadOnlyDictionary<int, string> Regions = new Dictionary<int, string>
    {
        [7] = "Минск",
        [5] = "Минская область",
        [1] = "Брестская область",
        [2] = "Гомельская область",
        [3] = "Гродненская область",
        [4] = "Могилевская область",
        [6] = "Витебская область",
    };

    /// <summary>Minsk district ids for the `ar` filter (region 7).</summary>
    public static readonly IReadOnlyDictionary<int, string> MinskDistricts = new Dictionary<int, string>
    {
        [22] = "Центральный",
        [23] = "Советский",
        [24] = "Первомайский",
        [25] = "Партизанский",
        [26] = "Заводской",
        [27] = "Ленинский",
        [28] = "Октябрьский",
        [29] = "Московский",
        [30] = "Фрунзенский",
    };

    public async Task<IReadOnlyList<Category>> GetAsync(CancellationToken ct)
    {
        if (_categories is not null) return _categories;

        var tree = await api.GetAsync("/category-tree/v1/category_tree", ct: ct);
        var list = new List<Category>();
        foreach (var parent in tree?["categories"] as JsonArray ?? [])
        {
            var id = parent!["id"]!.ToString();
            var name = parent["name"]!.ToString();
            list.Add(new(id, name, null, null));
            foreach (var sub in parent["subcategories"] as JsonArray ?? [])
                list.Add(new(sub!["id"]!.ToString(), sub["name"]!.ToString(), id, name));
        }
        return _categories = list;
    }
}

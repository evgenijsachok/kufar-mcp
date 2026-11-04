using System.Text.Json.Nodes;

namespace KufarMcp.Tests;

/// <summary>Anonymized payloads shaped like real Kufar responses captured on 2026-11-04.</summary>
internal static class Fixture
{
    public static JsonNode Load(string name) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)))!;
}

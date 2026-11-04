using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KufarMcp.Infrastructure;

public static class Json
{
    // Keep Cyrillic readable instead of \uXXXX escapes: it is what the model reads and costs far fewer tokens.
    public static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static readonly JsonSerializerOptions Indented = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };

    public static string Out(JsonNode? node) => node?.ToJsonString(Compact) ?? "null";
}

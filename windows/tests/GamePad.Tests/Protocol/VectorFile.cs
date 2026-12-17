using System.Text.Json;

namespace GamePad.Tests.Protocol;

/// <summary>protocol/test-vectors.json, copied next to the test assembly.</summary>
internal static class VectorFile
{
    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors.json")));
        return doc.RootElement.Clone();
    });

    public static JsonElement Get(string property) => Root.Value.GetProperty(property);

    public static byte[] Hex(this JsonElement e, string property) => Convert.FromHexString(e.GetProperty(property).GetString()!);
}

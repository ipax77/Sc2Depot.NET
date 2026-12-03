using System.Text.Json;

namespace Sc2GameSummary.Tests.Fixtures;

// Test-only access to copied, checked-in evidence. Never locates the repository,
// fetches missing files, runs a decoder, or writes replacement expectations.
internal static class FixtureFiles
{
    internal static string DirectoryPath => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    internal static byte[] ReadBytes(string relativePath) =>
        File.ReadAllBytes(Path.Combine(DirectoryPath, relativePath));

    internal static JsonElement ReadJson(string relativePath)
    {
        using JsonDocument document = JsonDocument.Parse(ReadBytes(relativePath));
        return document.RootElement.Clone();
    }

    internal static JsonElement InputManifest => ReadJson("manifest.json");

    internal static JsonElement ReferenceManifest => ReadJson("reference/manifest.json");

    internal static JsonElement Input(string label) => FindSample(InputManifest, label);

    internal static JsonElement Reference(string label) => FindSample(ReferenceManifest, label);

    internal static string RequiredString(JsonElement value, string propertyName) =>
        value.GetProperty(propertyName).GetString()
        ?? throw new InvalidDataException($"Fixture property '{propertyName}' must be a string.");

    private static JsonElement FindSample(JsonElement manifest, string label) =>
        manifest.GetProperty("samples").EnumerateArray()
            .Single(sample => string.Equals(RequiredString(sample, "label"), label, StringComparison.Ordinal));
}

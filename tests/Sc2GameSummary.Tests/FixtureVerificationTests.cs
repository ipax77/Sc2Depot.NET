using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Checks preserved evidence without decoding or regenerating it.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class FixtureVerificationTests
{
    /// <summary>Gets one named case for every input in the acquisition manifest.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.InputManifest
        .GetProperty("samples").EnumerateArray()
        .Select(sample => new object[] { FixtureFiles.RequiredString(sample, "label") });

    /// <summary>Guards against missing, duplicated, or unregistered fixture entries.</summary>
    [TestMethod]
    public void CatalogContainsTheCompleteCorpus()
    {
        JsonElement inputs = FixtureFiles.InputManifest;
        JsonElement reference = FixtureFiles.ReferenceManifest;
        Assert.AreEqual(1, inputs.GetProperty("formatVersion").GetInt32());
        Assert.AreEqual(1, reference.GetProperty("formatVersion").GetInt32());

        string[] labels = ["eu-talv-example", "us-commanders", "eu-commanders", "eu-pax-11256", "eu-pax-11257"];
        JsonElement[] samples = inputs.GetProperty("samples").EnumerateArray().ToArray();
        CollectionAssert.AreEquivalent(labels, samples.Select(sample => FixtureFiles.RequiredString(sample, "label")).ToArray());
        CollectionAssert.AreEquivalent(labels, reference.GetProperty("samples").EnumerateArray()
            .Select(sample => FixtureFiles.RequiredString(sample, "label")).ToArray());

        string[] files = samples.Select(sample => FixtureFiles.RequiredString(sample, "file")).ToArray();
        Assert.AreEqual(files.Length, files.Distinct(StringComparer.Ordinal).Count());
        CollectionAssert.AreEquivalent(files, reference.GetProperty("samples").EnumerateArray()
            .Select(sample => FixtureFiles.RequiredString(sample, "file")).ToArray());
        CollectionAssert.AreEquivalent(files, FileNames("", "*.s2gs"));
        CollectionAssert.AreEquivalent(samples.Select(sample => FixtureFiles.RequiredString(sample, "metadataFile")).ToArray(),
            FileNames("", "*.match.json"));
        CollectionAssert.AreEquivalent(samples.Where(sample => sample.TryGetProperty("replay", out _))
            .Select(sample => FixtureFiles.RequiredString(sample.GetProperty("replay"), "file")).ToArray(),
            FileNames("", "*.SC2Replay"));

        string[] outputs = samples.SelectMany(sample =>
        {
            string hash = FixtureFiles.RequiredString(sample, "sha256");
            return new[] { $"{hash}.structure.json", $"{hash}.summary.json" };
        }).ToArray();
        CollectionAssert.AreEquivalent(outputs, reference.GetProperty("outputs").EnumerateObject()
            .Select(output => output.Name).ToArray());
        CollectionAssert.AreEquivalent(outputs.Append("manifest.json").ToArray(), FileNames("reference", "*.json"));
    }

    /// <summary>Checks stored bytes, API identity, and any paired replay against provenance.</summary>
    /// <param name="label">The acquisition manifest's sample label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void InputMatchesProvenance(string label)
    {
        JsonElement input = FixtureFiles.Input(label);
        string file = FixtureFiles.RequiredString(input, "file");
        string hash = FixtureFiles.RequiredString(input, "sha256");
        Assert.AreEqual($"{hash}.s2gs", file, label);
        VerifyStoredFile(input);

        JsonElement metadata = FixtureFiles.ReadJson(FixtureFiles.RequiredString(input, "metadataFile"));
        Assert.AreEqual(hash, FixtureFiles.RequiredString(metadata.GetProperty("match"), "hash"), label);

        if (input.TryGetProperty("replay", out JsonElement replay))
        {
            VerifyStoredFile(replay);
        }
    }

    /// <summary>Loads all structural roots and verifies baseline hashes and recorded byte spans.</summary>
    /// <param name="label">The acquisition manifest's sample label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void BaselinesMatchReferenceManifest(string label)
    {
        JsonElement input = FixtureFiles.Input(label);
        JsonElement reference = FixtureFiles.Reference(label);
        string hash = FixtureFiles.RequiredString(input, "sha256");
        Assert.AreEqual(hash, FixtureFiles.RequiredString(reference, "sha256"), label);
        Assert.AreEqual(FixtureFiles.RequiredString(input, "file"), FixtureFiles.RequiredString(reference, "file"), label);

        JsonElement structure = ReadVerifiedBaseline($"{hash}.structure.json");
        JsonElement summary = ReadVerifiedBaseline($"{hash}.summary.json");
        Assert.AreEqual(FixtureFiles.RequiredString(input, "file"), FixtureFiles.RequiredString(summary, "file"), label);

        JsonElement roots = structure.GetProperty("$roots");
        JsonElement spans = reference.GetProperty("roots");
        Assert.AreEqual(15, roots.GetArrayLength(), label);
        Assert.AreEqual(roots.GetArrayLength(), spans.GetArrayLength(), label);
        int previousEnd = 0;
        for (int index = 0; index < roots.GetArrayLength(); index++)
        {
            JsonElement root = roots[index];
            JsonElement span = spans[index];
            string context = $"{label}, root {index}";
            Assert.AreEqual(FixtureFiles.RequiredString(span, "type"), FixtureFiles.RequiredString(root, "$type"), context);
            Assert.AreEqual(JsonValueKind.Object, root.GetProperty("value").ValueKind, context);
            Assert.AreEqual(previousEnd, span.GetProperty("offset").GetInt32(), context);
            int end = span.GetProperty("end").GetInt32();
            Assert.IsGreaterThan(previousEnd, end, context);
            previousEnd = end;
        }

        int inflatedBytes = reference.GetProperty("inflatedBytes").GetInt32();
        Assert.AreEqual(inflatedBytes, previousEnd, label);
        Assert.AreEqual(inflatedBytes, reference.GetProperty("consumedBytes").GetInt32(), label);
        JsonElement validation = input.GetProperty("validation");
        Assert.AreEqual(inflatedBytes, validation.GetProperty("declaredUncompressedBytes").GetInt32(), label);
        Assert.AreEqual(inflatedBytes, validation.GetProperty("actualUncompressedBytes").GetInt32(), label);
        Assert.IsTrue(reference.GetProperty("rawRoundtrip").GetBoolean(), label);
        Assert.IsTrue(reference.GetProperty("namedJsonRoundtrip").GetBoolean(), label);
    }

    private static string[] FileNames(string directory, string pattern) =>
        Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, directory), pattern)
            .Select(path => Path.GetFileName(path)).ToArray();

    private static void VerifyStoredFile(JsonElement entry)
    {
        string file = FixtureFiles.RequiredString(entry, "file");
        byte[] bytes = FixtureFiles.ReadBytes(file);
        Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), bytes.Length, file);
        Assert.AreEqual(FixtureFiles.RequiredString(entry, "sha256"), Convert.ToHexStringLower(SHA256.HashData(bytes)), file);
    }

    private static JsonElement ReadVerifiedBaseline(string file)
    {
        byte[] bytes = FixtureFiles.ReadBytes($"reference/{file}");
        string expectedHash = FixtureFiles.RequiredString(FixtureFiles.ReferenceManifest.GetProperty("outputs"), file);
        Assert.AreEqual(expectedHash, Convert.ToHexStringLower(SHA256.HashData(bytes)), file);
        using JsonDocument document = JsonDocument.Parse(bytes);
        return document.RootElement.Clone();
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;

namespace Sc2Depot.Tests;

/// <summary>Checks S10 map-header evidence offline without claiming .NET decoding support.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MapHeaderFixtureVerificationTests
{
    private const string RootType = "Battlenet::S2Map::Header";
    private static JsonElement Manifest => FixtureFiles.ReadJson("map-headers/manifest.json");
    private static JsonElement Reference => FixtureFiles.ReadJson("map-headers/reference.json");

    /// <summary>Gets each preserved map-header case from its acquisition manifest.</summary>
    public static IEnumerable<object[]> Samples => Manifest.GetProperty("samples").EnumerateArray()
        .Select(sample => new object[] { FixtureFiles.RequiredString(sample, "label") });

    /// <summary>Checks complete inventories and the pinned base-catalog identity.</summary>
    [TestMethod]
    public void CorpusAndReferenceIdentityAreComplete()
    {
        string[] labels = ["eu-multiple-variants", "eu-small-mod", "us-large-result-table", "eu-small-mod-optionals"];
        JsonElement[] inputs = Manifest.GetProperty("samples").EnumerateArray().ToArray();
        JsonElement[] references = Reference.GetProperty("samples").EnumerateArray().ToArray();
        foreach (JsonElement catalog in new[] { Manifest, Reference })
        {
            Assert.AreEqual(1, catalog.GetProperty("formatVersion").GetInt32());
            CollectionAssert.AreEquivalent(labels, catalog.GetProperty("samples").EnumerateArray()
                .Select(sample => FixtureFiles.RequiredString(sample, "label")).ToArray());
            JsonElement identity = catalog.GetProperty("reference");
            Assert.AreEqual("Battlenet", FixtureFiles.RequiredString(identity, "catalog"));
            Assert.AreEqual(96921, identity.GetProperty("schemaBuild").GetInt32());
            Assert.AreEqual(RootType, FixtureFiles.RequiredString(identity, "rootType"));
            Assert.AreEqual("https://github.com/sc2-arcade-watcher/sc2-file-format-docs",
                FixtureFiles.RequiredString(identity, "repository"));
            Assert.AreEqual("47a4ad3951e36a66ecd78c12b98e0fd24a61e49f", FixtureFiles.RequiredString(identity, "revision"));
            Assert.AreEqual("f9bb77b4e09ba66d67dcd4e914123b9563455d41", FixtureFiles.RequiredString(identity, "decoderGitBlobSha"));
            Assert.AreEqual("bd1c8507581141c26dc95b447dd7376c9eab5512", FixtureFiles.RequiredString(identity, "schemaGitBlobSha"));
        }

        string[] files = inputs.Select(sample => FixtureFiles.RequiredString(sample, "file")).ToArray();
        Assert.AreEqual(files.Length, files.Distinct(StringComparer.Ordinal).Count());
        CollectionAssert.AreEquivalent(files, references.Select(sample => FixtureFiles.RequiredString(sample, "file")).ToArray());
        CollectionAssert.AreEquivalent(files, FileNames("*.s2mh"));
        string[] baselineFiles = references.Select(sample => FixtureFiles.RequiredString(sample.GetProperty("structure"), "file"))
            .Append("manifest.json").Append("reference.json").ToArray();
        CollectionAssert.AreEquivalent(baselineFiles, FileNames("*.json"));
    }

    /// <summary>Verifies unchanged source bytes, cache-relative provenance, and plain-BSN encoding.</summary>
    /// <param name="label">The preserved case label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void InputMatchesProvenance(string label)
    {
        JsonElement input = Sample(Manifest, label);
        string file = FixtureFiles.RequiredString(input, "file");
        string hash = FixtureFiles.RequiredString(input, "sha256");
        Assert.AreEqual($"{hash}.s2mh", file);
        Assert.AreEqual($"{hash[..2]}/{hash[2..4]}/{file}", FixtureFiles.RequiredString(input, "sourceRelativePath"));
        Assert.AreEqual("plain-bsn", FixtureFiles.RequiredString(input, "encoding"));
        Assert.AreEqual(TimeSpan.Zero, input.GetProperty("acquiredAtUtc").GetDateTimeOffset().Offset);
        byte[] bytes = ReadVerifiedFile(input);
        Assert.AreEqual((byte)5, bytes[0], "These four files start with the BSN Struct tag, not a ZpmC wrapper.");
    }

    /// <summary>Checks baseline hashes, embedded metadata, and recorded single-root consumption and roundtrips.</summary>
    /// <param name="label">The preserved case label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void BaselineMatchesRecordedReferenceEvidence(string label)
    {
        JsonElement input = Sample(Manifest, label);
        JsonElement reference = Sample(Reference, label);
        string hash = FixtureFiles.RequiredString(input, "sha256");
        Assert.AreEqual(FixtureFiles.RequiredString(input, "file"), FixtureFiles.RequiredString(reference, "file"));
        Assert.AreEqual(hash, FixtureFiles.RequiredString(reference, "sha256"));
        Assert.AreEqual(hash, FixtureFiles.RequiredString(reference, "payloadSha256"));
        int size = input.GetProperty("bytes").GetInt32();
        Assert.AreEqual(size, reference.GetProperty("bytes").GetInt32());
        Assert.AreEqual(size, reference.GetProperty("payloadBytes").GetInt32());
        Assert.AreEqual(size, reference.GetProperty("consumedBytes").GetInt32());
        Assert.IsTrue(reference.GetProperty("rawRoundtrip").GetBoolean());
        Assert.IsTrue(reference.GetProperty("namedJsonRoundtrip").GetBoolean());
        JsonElement spans = reference.GetProperty("roots");
        Assert.AreEqual(1, spans.GetArrayLength());
        Assert.AreEqual(RootType, FixtureFiles.RequiredString(spans[0], "type"));
        Assert.AreEqual(0, spans[0].GetProperty("offset").GetInt32());
        Assert.AreEqual(size, spans[0].GetProperty("end").GetInt32());

        JsonElement baseline = reference.GetProperty("structure");
        Assert.AreEqual($"{hash}.structure.json", FixtureFiles.RequiredString(baseline, "file"));
        using JsonDocument document = JsonDocument.Parse(ReadVerifiedFile(baseline));
        JsonElement roots = document.RootElement.GetProperty("$roots");
        Assert.AreEqual(1, roots.GetArrayLength());
        Assert.AreEqual(RootType, FixtureFiles.RequiredString(roots[0], "$type"));
        JsonElement value = roots[0].GetProperty("value");
        Assert.AreEqual(JsonValueKind.Object, value.GetProperty("m_game").ValueKind);
        JsonElement bnet = value.GetProperty("m_bnet");
        JsonElement observed = input.GetProperty("observed");
        Assert.AreEqual(FixtureFiles.RequiredString(observed, "filename"), FixtureFiles.RequiredString(bnet, "m_name"));
        Assert.AreEqual(observed.GetProperty("mapId").GetInt32(), bnet.GetProperty("m_handle").GetProperty("m_id").GetInt32());
        Assert.AreEqual(observed.GetProperty("rawVersion").GetInt32(), bnet.GetProperty("m_handle").GetProperty("m_version").GetInt32());
        Assert.AreEqual(observed.GetProperty("variantCount").GetInt32(), bnet.GetProperty("m_variants").GetArrayLength());
        Assert.AreEqual(observed.GetProperty("localeCount").GetInt32(), bnet.GetProperty("m_locales").GetArrayLength());
        Assert.AreEqual(observed.GetProperty("resultDefinitionCount").GetInt32(), bnet.GetProperty("m_resultDefinitions").GetArrayLength());
    }

    private static JsonElement Sample(JsonElement manifest, string label) => manifest.GetProperty("samples").EnumerateArray()
        .Single(sample => string.Equals(FixtureFiles.RequiredString(sample, "label"), label, StringComparison.Ordinal));

    private static string[] FileNames(string pattern) => Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "map-headers"), pattern)
        .Select(path => Path.GetFileName(path)).ToArray();

    private static byte[] ReadVerifiedFile(JsonElement entry)
    {
        string file = FixtureFiles.RequiredString(entry, "file");
        byte[] bytes = FixtureFiles.ReadBytes($"map-headers/{file}");
        Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), bytes.Length, file);
        Assert.AreEqual(FixtureFiles.RequiredString(entry, "sha256"), Convert.ToHexStringLower(SHA256.HashData(bytes)), file);
        return bytes;
    }
}

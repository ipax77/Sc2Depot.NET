using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Sc2Depot.Cli;
using Sc2Depot.Tests.Fixtures;

namespace Sc2Depot.Tests;

/// <summary>Checks extension-based CLI dispatch and lossless map-header export.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MapHeaderCliTests
{
    /// <summary>Gets each unchanged real header for both ordinary and complete-root export.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("map-headers/manifest.json")
        .GetProperty("samples").EnumerateArray().SelectMany(sample => new[]
        {
            new object[] { sample.GetProperty("file").GetString()!, false },
            new object[] { sample.GetProperty("file").GetString()!, true },
        });

    /// <summary>Exports all four real files via automatic paths or explicitly selected binary stdin.</summary>
    /// <param name="filename">The original hash-addressed fixture filename.</param>
    /// <param name="raw">Whether to include the complete root and use stdin.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void ExportsRealMapHeaders(string filename, bool raw)
    {
        string path = Path.Combine(FixtureFiles.DirectoryPath, "map-headers", filename);
        byte[] bytes = File.ReadAllBytes(path);
        MapHeader expected = MapHeaderParser.Parse(bytes);
        using ChunkedReadStream input = new(bytes, 7);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        string[] args = raw ? ["--format", "s2mh", "--raw", "--compact", "-"] : [path];
        Assert.AreEqual(0, CliApplication.Run(args, input, output, error), error.ToString());
        Assert.AreEqual("", error.ToString());
        Assert.IsFalse(input.IsDisposed);
        Assert.AreEqual(raw ? bytes.Length : 0, input.BytesRead);
        string json = output.ToString();
        Assert.AreEqual(!raw, json.TrimEnd().Contains('\n', StringComparison.Ordinal));
        using JsonDocument document = JsonDocument.Parse(json, new() { MaxDepth = 512 });
        Assert.AreEqual(1, document.RootElement.GetProperty("formatVersion").GetInt32());
        Assert.IsFalse(document.RootElement.TryGetProperty("summary", out _));
        JsonElement header = document.RootElement.GetProperty("mapHeader");
        Assert.AreEqual(expected.Id?.ToString(CultureInfo.InvariantCulture), header.GetProperty("id").GetString());
        Assert.AreEqual(expected.Version?.ToString(CultureInfo.InvariantCulture), header.GetProperty("version").GetString());
        Assert.AreEqual(expected.FileName, header.GetProperty("fileName").GetString());
        CollectionAssert.AreEqual(expected.FileNameBytes!.Value.ToArray(), header.GetProperty("fileNameBytes").GetBytesFromBase64());
        Assert.AreEqual(expected.ConsumedBytes, header.GetProperty("consumedBytes").GetInt32());
        JsonElement handle = header.GetProperty("archiveHandle");
        Assert.AreEqual(expected.ArchiveHandle!.Usage?.ToString(), handle.GetProperty("usage").GetString());
        Assert.AreEqual(expected.ArchiveHandle.Region?.ToString(), handle.GetProperty("region").GetString());
        Assert.AreEqual(expected.ArchiveHandle.Sha256, handle.GetProperty("sha256").GetString());
        Assert.IsFalse(handle.TryGetProperty("raw", out _));
        Assert.AreEqual(expected.Localization.Locales.Count, header.GetProperty("localization").GetProperty("locales").GetArrayLength());
        Assert.AreEqual(expected.WorkingSetLocalization.Locales.Count, header.GetProperty("workingSetLocalization").GetProperty("locales").GetArrayLength());
        VerifyNodes(expected.Variants, header.GetProperty("variants"));
        VerifyNodes(expected.Dependencies, header.GetProperty("dependencies"));
        VerifyNodes(expected.AttributeDefinitions, header.GetProperty("attributeDefinitions"));
        VerifyNodes(expected.ResultDefinitions, header.GetProperty("resultDefinitions"));
        VerifyNode(expected.WorkingSet!, header.GetProperty("workingSet"));
        Assert.AreEqual(raw, header.TryGetProperty("raw", out JsonElement root));
        if (raw)
        {
            VerifyNode(expected.Raw, root);
            CollectionAssert.AreEqual(bytes, root.GetProperty("wireBytes").GetBytesFromBase64());
        }
    }

    /// <summary>Supports case-insensitive extensions, explicit overrides and extensionless input.</summary>
    /// <param name="extension">The input filename suffix.</param>
    /// <param name="format">An optional explicit format.</param>
    [TestMethod]
    [DataRow(".S2MH", null)]
    [DataRow(".s2Mh", null)]
    [DataRow("", "s2mh")]
    [DataRow(".bin", "S2MH")]
    [DataRow(".s2gs", "s2mh")]
    [DataRow(".s2mi", "s2mh")]
    public void SelectsMapFormat(string extension, string? format)
    {
        WithFile(extension, [5, 0], path =>
        {
            string[] args = format is null ? ["--", path] : ["--format", format, "--", path];
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using StringWriter error = new(CultureInfo.InvariantCulture);
            Assert.AreEqual(0, CliApplication.Run(args, Stream.Null, output, error), error.ToString());
            using JsonDocument json = JsonDocument.Parse(output.ToString());
            Assert.IsTrue(json.RootElement.TryGetProperty("mapHeader", out _));
        });
    }

    /// <summary>Summary format selection preserves the original serialized envelope and content exactly.</summary>
    /// <param name="extension">The source suffix.</param>
    /// <param name="format">An optional explicit override.</param>
    [TestMethod]
    [DataRow(".S2GS", null)]
    [DataRow(".s2mh", "S2GS")]
    [DataRow(".s2mi", "S2GS")]
    [DataRow("", "s2gs")]
    public void SummaryExportRemainsCompatible(string extension, string? format)
    {
        byte[] bytes = SummaryWireFixture.Minimal();
        WithFile(extension, bytes, path =>
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using StringWriter error = new(CultureInfo.InvariantCulture);
            string[] args = format is null ? ["--compact", path] : [path, "--format", format, "--compact"];
            Assert.AreEqual(0, CliApplication.Run(args, Stream.Null, output, error), error.ToString());
            Assert.AreEqual(DepotJson.Serialize(GameSummaryParser.Parse(bytes), false, true) + output.NewLine, output.ToString());
        });
    }

    /// <summary>Rejects ambiguous/invalid formats without consuming stdin or writing JSON.</summary>
    /// <param name="args">Invalid invocation.</param>
    [TestMethod]
    [DataRow(new[] { "--format" })]
    [DataRow(new[] { "--format", "s2ml", "-" })]
    [DataRow(new[] { "--format", "--raw", "-" })]
    [DataRow(new[] { "--format", "s2mh" })]
    [DataRow(new[] { "--format", "s2mh", "--format", "s2mh", "-" })]
    [DataRow(new[] { "--format", "s2gs", "--format", "s2mh", "-" })]
    [DataRow(new[] { "input" })]
    [DataRow(new[] { "input.s2ml" })]
    [DataRow(new[] { "input.s2mh.bin" })]
    [DataRow(new[] { "--format", "s2mh", "one", "two" })]
    public void FormatErrorsAreUsageErrors(string[] args)
    {
        using ChunkedReadStream input = new([5, 0]);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(2, CliApplication.Run(args, input, output, error));
        Assert.AreEqual("", output.ToString());
        Assert.IsFalse(string.IsNullOrEmpty(error.ToString()));
        Assert.AreEqual(0, input.BytesRead);
        Assert.IsFalse(input.IsDisposed);
    }

    /// <summary>A recognized filename selects exactly one decoder; mislabeled data is not retried as another format.</summary>
    [TestMethod]
    public void DoesNotGuessFromContent()
    {
        WithFile(".s2gs", [5, 0], path => VerifyFailure([path], []));
        WithFile(".s2mh", SummaryWireFixture.Minimal(), path => VerifyFailure([path], []));
        VerifyFailure(["-"], [5, 0]); // Bare stdin remains S2GS.
        VerifyFailure(["--format", "s2mh", "-"], SummaryWireFixture.Container([5, 0]));
        VerifyFailure(["--format", "s2mh", "-"], [5]);
        VerifyFailure(["--format", "s2mh", "-"], [5, 0, 0]);
        VerifyFailure(["missing-map.s2mh"], []);
        VerifyFailure(["--", "--format.s2mh"], []); // An option-like path is an input failure, not a usage error.
    }

    /// <summary>Strict selection reaches the S2MH parser; lenient JSON preserves invalid filename bytes.</summary>
    [TestMethod]
    public void StrictAndRawOptionsApplyToMapHeaders()
    {
        byte[] bytes = SummaryWireFixture.Struct((0, SummaryWireFixture.Struct(
            (0, SummaryWireFixture.Struct((0, SummaryWireFixture.Number(ulong.MaxValue)))),
            (1, [2, 2, 255]))));
        VerifyFailure(["--format", "s2mh", "--strict", "-"], bytes);
        using MemoryStream input = new(bytes);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(0, CliApplication.Run(["--raw", "--format", "s2mh", "-"], input, output, error), error.ToString());
        using JsonDocument document = JsonDocument.Parse(output.ToString());
        JsonElement header = document.RootElement.GetProperty("mapHeader");
        Assert.AreEqual("18446744073709551615", header.GetProperty("id").GetString());
        Assert.AreEqual(JsonValueKind.Null, header.GetProperty("fileName").ValueKind);
        CollectionAssert.AreEqual(new byte[] { 255 }, header.GetProperty("fileNameBytes").GetBytesFromBase64());
        VerifyNode(MapHeaderParser.Parse(bytes).Raw, header.GetProperty("raw"));
    }

    private static void VerifyFailure(string[] args, byte[] bytes)
    {
        using ChunkedReadStream input = new(bytes);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(1, CliApplication.Run(args, input, output, error));
        Assert.AreEqual("", output.ToString());
        StringAssert.Contains(error.ToString(), "sc2depot:", StringComparison.Ordinal);
        Assert.IsFalse(input.IsDisposed);
    }

    private static void WithFile(string extension, byte[] bytes, Action<string> action)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        try
        {
            File.WriteAllBytes(path, bytes);
            action(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void VerifyNodes(IReadOnlyList<SummaryValue> expected, JsonElement actual)
    {
        Assert.AreEqual(expected.Count, actual.GetArrayLength());
        for (int index = 0; index < expected.Count; index++)
        {
            VerifyNode(expected[index], actual[index]);
        }
    }

    private static void VerifyNode(SummaryValue expected, JsonElement actual)
    {
        Assert.AreEqual(expected.TypeName, actual.GetProperty("typeName").GetString());
        Assert.AreEqual(expected.TypeKind, actual.GetProperty("typeKind").GetString());
        Assert.AreEqual(expected.WireTag, actual.GetProperty("wireTag").GetInt32());
        Assert.AreEqual(expected.Offset, actual.GetProperty("offset").GetInt32());
        Assert.AreEqual(expected.End, actual.GetProperty("end").GetInt32());
        CollectionAssert.AreEqual(expected.WireBytes.ToArray(), actual.GetProperty("wireBytes").GetBytesFromBase64());
        Assert.AreEqual(expected.Number?.ToString(CultureInfo.InvariantCulture), actual.GetProperty("number").GetString());
        CollectionAssert.AreEqual(expected.MissingFields.ToArray(), actual.GetProperty("missingFields").EnumerateArray()
            .Select(field => field.GetString()!).ToArray());
        if (expected.Child is SummaryValue child)
        {
            VerifyNode(child, actual.GetProperty("child"));
        }

        if (expected.Items is { } items)
        {
            VerifyNodes(items, actual.GetProperty("items"));
        }

        if (expected.Fields is { } fields)
        {
            JsonElement exportedFields = actual.GetProperty("fields");
            Assert.AreEqual(fields.Count, exportedFields.GetArrayLength());
            for (int index = 0; index < fields.Count; index++)
            {
                Assert.AreEqual(fields[index].Name, exportedFields[index].GetProperty("name").GetString());
                Assert.AreEqual(fields[index].Tag.ToString(CultureInfo.InvariantCulture), exportedFields[index].GetProperty("tag").GetString());
                VerifyNode(fields[index].Value, exportedFields[index].GetProperty("value"));
            }
        }
    }
}

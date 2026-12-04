using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Sc2Depot.Cli;
using Sc2Depot.Tests.Fixtures;

namespace Sc2Depot.Tests;

/// <summary>Checks extension-based CLI dispatch and lossless map-information export.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MapInfoCliTests
{
    /// <summary>Gets the real cases in ordinary and raw export modes.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("map-info/manifest.json")
        .GetProperty("samples").EnumerateArray().SelectMany(sample => new[]
        {
            new object[] { sample.GetProperty("file").GetString()!, false },
            new object[] { sample.GetProperty("file").GetString()!, true },
        });

    /// <summary>Exports every real document via filenames and explicitly selected binary stdin.</summary>
    /// <param name="filename">The original fixture filename.</param>
    /// <param name="raw">Whether to use stdin and include complete raw data.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void ExportsRealMapInformation(string filename, bool raw)
    {
        string path = Path.Combine(FixtureFiles.DirectoryPath, "map-info", filename);
        byte[] bytes = File.ReadAllBytes(path);
        MapInfo expected = MapInfoParser.Parse(bytes, new() { AllowLegacyTrailingByte = true });
        using ChunkedReadStream input = new(bytes, 7);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        List<string> args = raw ? ["--format", "s2mi", "--raw", "--compact", "-"] : [path];
        if (!expected.TrailingBytes.IsEmpty)
        {
            VerifyFailure([path], []);
            args.Insert(0, "--allow-legacy-trailing-byte");
        }

        Assert.AreEqual(0, CliApplication.Run(args.ToArray(), input, output, error), error.ToString());
        Assert.AreEqual("", error.ToString());
        Assert.IsFalse(input.IsDisposed);
        Assert.AreEqual(raw ? bytes.Length : 0, input.BytesRead);
        Assert.AreEqual(!raw, output.ToString().TrimEnd().Contains('\n', StringComparison.Ordinal));
        using JsonDocument document = JsonDocument.Parse(output.ToString(), new() { MaxDepth = 512 });
        Assert.AreEqual(1, document.RootElement.GetProperty("formatVersion").GetInt32());
        Assert.IsFalse(document.RootElement.TryGetProperty("summary", out _));
        Assert.IsFalse(document.RootElement.TryGetProperty("mapHeader", out _));
        JsonElement info = document.RootElement.GetProperty("mapInfo");
        Assert.AreEqual(expected.Id?.ToString(CultureInfo.InvariantCulture), info.GetProperty("id").GetString());
        Assert.AreEqual(expected.Version?.ToString(CultureInfo.InvariantCulture), info.GetProperty("version").GetString());
        Assert.AreEqual(expected.Name, info.GetProperty("name").GetString());
        CollectionAssert.AreEqual(expected.NameBytes!.Value.ToArray(), info.GetProperty("nameBytes").GetBytesFromBase64());
        Assert.AreEqual(expected.MapSize?.ToString(CultureInfo.InvariantCulture), info.GetProperty("mapSize").GetString());
        Assert.AreEqual(expected.UploadTime?.ToString(CultureInfo.InvariantCulture), info.GetProperty("uploadTime").GetString());
        Assert.AreEqual(expected.CreatedTime?.ToString(CultureInfo.InvariantCulture), info.GetProperty("createdTime").GetString());
        Assert.AreEqual(expected.LastPublishTime?.ToString(CultureInfo.InvariantCulture), info.GetProperty("lastPublishTime").GetString());
        Assert.AreEqual(expected.FirstPublicPublishTime?.ToString(CultureInfo.InvariantCulture), info.GetProperty("firstPublicPublishTime").GetString());
        Assert.AreEqual(expected.MainLocale?.ToString(), info.GetProperty("mainLocale").GetString());
        Assert.AreEqual(expected.IsMod, info.GetProperty("isMod").GetBoolean());
        Assert.AreEqual(expected.IsMelee, info.GetProperty("isMelee").GetBoolean());
        Assert.AreEqual(expected.IsLocked, info.GetProperty("isLocked").GetBoolean());
        Assert.AreEqual(expected.IsPrivate, info.GetProperty("isPrivate").GetBoolean());
        Assert.AreEqual(expected.IsLatestVersion, info.GetProperty("isLatestVersion").GetBoolean());
        Assert.AreEqual(expected.ConsumedBytes, info.GetProperty("consumedBytes").GetInt32());
        CollectionAssert.AreEqual(expected.TrailingBytes.ToArray(), info.GetProperty("trailingBytes").GetBytesFromBase64());
        JsonElement handle = info.GetProperty("headerHandle");
        Assert.AreEqual(expected.HeaderHandle!.Sha256, handle.GetProperty("sha256").GetString());
        Assert.AreEqual(expected.HeaderHandle.Usage?.ToString(), handle.GetProperty("usage").GetString());
        Assert.AreEqual(expected.HeaderHandle.Region?.ToString(), handle.GetProperty("region").GetString());
        Assert.IsFalse(handle.TryGetProperty("raw", out _));
        VerifyNode(expected.AuthorToonName!, info.GetProperty("authorToonName"));
        VerifyNode(expected.AuthorToonHandle!, info.GetProperty("authorToonHandle"));
        VerifyNode(expected.ProfileRecordAddress!, info.GetProperty("profileRecordAddress"));
        VerifyNodes(expected.Labels, info.GetProperty("labels"));
        VerifyNodes(expected.ClusterChildren, info.GetProperty("clusterChildren"));
        Assert.AreEqual(JsonValueKind.Null, info.GetProperty("clusterParent").ValueKind);
        Assert.AreEqual(raw, info.TryGetProperty("raw", out JsonElement root));
        Assert.AreEqual(raw, info.TryGetProperty("inputBytes", out JsonElement original));
        if (raw)
        {
            VerifyNode(expected.Raw, root);
            CollectionAssert.AreEqual(bytes, original.GetBytesFromBase64());
            CollectionAssert.AreEqual(bytes,
                root.GetProperty("wireBytes").GetBytesFromBase64().Concat(info.GetProperty("trailingBytes").GetBytesFromBase64()).ToArray());
        }
    }

    /// <summary>Supports case-insensitive extensions, explicit overrides and extensionless input.</summary>
    /// <param name="extension">The filename suffix.</param>
    /// <param name="format">The optional explicit format.</param>
    [TestMethod]
    [DataRow(".S2MI", null)]
    [DataRow(".s2Mi", null)]
    [DataRow("", "s2mi")]
    [DataRow(".bin", "S2MI")]
    [DataRow(".s2gs", "s2mi")]
    [DataRow(".s2mh", "s2mi")]
    public void SelectsMapInfoFormat(string extension, string? format)
    {
        WithFile(extension, [5, 0], path =>
        {
            string[] args = format is null ? ["--", path] : ["--format", format, "--", path];
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using StringWriter error = new(CultureInfo.InvariantCulture);
            Assert.AreEqual(0, CliApplication.Run(args, Stream.Null, output, error), error.ToString());
            using JsonDocument document = JsonDocument.Parse(output.ToString());
            JsonElement info = document.RootElement.GetProperty("mapInfo");
            Assert.AreEqual(JsonValueKind.Null, info.GetProperty("id").ValueKind);
            Assert.AreEqual(JsonValueKind.Null, info.GetProperty("isMod").ValueKind);
            Assert.AreEqual("", info.GetProperty("trailingBytes").GetString());
            Assert.IsFalse(info.TryGetProperty("raw", out _));
            Assert.IsFalse(info.TryGetProperty("inputBytes", out _));
        });
    }

    /// <summary>Rejects invalid format/flag combinations before reading any input.</summary>
    /// <param name="args">Invalid invocation.</param>
    [TestMethod]
    [DataRow(new[] { "--allow-legacy-trailing-byte", "-" })]
    [DataRow(new[] { "--allow-legacy-trailing-byte", "missing.s2mh" })]
    [DataRow(new[] { "--allow-legacy-trailing-byte", "--format", "s2gs", "missing.s2mi" })]
    [DataRow(new[] { "--format", "s2mi", "--format", "s2mi", "-" })]
    [DataRow(new[] { "--format", "s2mi", "--format", "s2gs", "-" })]
    [DataRow(new[] { "--format", "s2mi" })]
    [DataRow(new[] { "--format", "s2mi", "one", "two" })]
    [DataRow(new[] { "map.s2mi.bin" })]
    public void InvalidArgumentsDoNotConsumeInput(string[] args)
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

    /// <summary>Retains the suffix independently of raw mode and schema strictness.</summary>
    /// <param name="strict">Whether schema bounds are enabled.</param>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LegacySuffixRequiresExplicitOptIn(bool strict)
    {
        byte[] bytes = [5, 0, 116];
        VerifyFailure(["--format", "s2mi", "-"], bytes);
        List<string> args = ["--format", "s2mi", "--allow-legacy-trailing-byte", "-"];
        if (strict)
        {
            args.Insert(0, "--strict");
        }

        using ChunkedReadStream input = new(bytes, 1);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(0, CliApplication.Run(args.ToArray(), input, output, error), error.ToString());
        using JsonDocument document = JsonDocument.Parse(output.ToString());
        JsonElement info = document.RootElement.GetProperty("mapInfo");
        Assert.AreEqual(2, info.GetProperty("consumedBytes").GetInt32());
        Assert.AreEqual("dA==", info.GetProperty("trailingBytes").GetString());
        Assert.IsFalse(info.TryGetProperty("inputBytes", out _));
        Assert.IsFalse(input.IsDisposed);
        VerifyFailure(args.ToArray(), [5, 0, 116, 0]);
        VerifyFailure(args.ToArray(), [5, 0, 5, 0]);
    }

    /// <summary>Rejects invalid/wrapped inputs without guessing another format or writing partial output.</summary>
    [TestMethod]
    public void ParseFailuresLeaveOutputEmptyAndInputOpen()
    {
        VerifyFailure(["missing-map.s2mi"], []);
        VerifyFailure(["--format", "s2mi", "-"], [5]);
        VerifyFailure(["--format", "s2mi", "-"], SummaryWireFixture.Container([5, 0]));
        WithFile(".s2mi", SummaryWireFixture.Minimal(), path => VerifyFailure([path], []));
        VerifyFailure(["-"], [5, 0]);
        VerifyFailure(["--", "--allow-legacy-trailing-byte.s2mi"], []);
    }

    /// <summary>Preserves numeric precision, unknown fields, duplicates and invalid UTF-8 bytes in raw JSON.</summary>
    [TestMethod]
    public void StrictAndRawOptionsApplyToMapInformation()
    {
        byte[] label = [7, 255, 0, 0, 1];
        byte[] bytes = SummaryWireFixture.Struct((0, SummaryWireFixture.Struct(
            (0, SummaryWireFixture.Struct((0, SummaryWireFixture.Number(ulong.MaxValue)))),
            (7, [2, 2, 255]), (17, SummaryWireFixture.Array(label, label)),
            (99, SummaryWireFixture.Number(-42)))));
        VerifyFailure(["--strict", "--format", "s2mi", "-"], bytes);
        using MemoryStream input = new(bytes);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(0, CliApplication.Run(["--format", "s2mi", "--raw", "-"], input, output, error), error.ToString());
        using JsonDocument document = JsonDocument.Parse(output.ToString());
        JsonElement info = document.RootElement.GetProperty("mapInfo");
        Assert.AreEqual("18446744073709551615", info.GetProperty("id").GetString());
        Assert.AreEqual(JsonValueKind.Null, info.GetProperty("name").ValueKind);
        Assert.AreEqual("/w==", info.GetProperty("nameBytes").GetString());
        Assert.AreEqual(2, info.GetProperty("labels").GetArrayLength());
        Assert.AreEqual("ÿ\0\0\u0001", info.GetProperty("labels")[0].GetProperty("fourCC").GetString());
        VerifyNode(MapInfoParser.Parse(bytes).Raw, info.GetProperty("raw"));
        CollectionAssert.AreEqual(bytes, info.GetProperty("inputBytes").GetBytesFromBase64());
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

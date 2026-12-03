using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Validates S2MI reference trees, ownership, legacy suffixes and resource policies.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MapInfoParserTests
{
    private static readonly string[] ExpectedLabels = ["eu-official-mod", "cn-legacy-suffix", "eu-long-name", "eu-direct-strike"];

    /// <summary>Gets the four preserved reference cases.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("map-info/manifest.json")
        .GetProperty("samples").EnumerateArray().Select(sample => new object[] { sample.GetProperty("label").GetString()! });

    /// <summary>Requires the complete corpus, reference identity and recorded boundaries without regenerating evidence.</summary>
    [TestMethod]
    public void PreservedCorpusInventoryAndIdentityMatch()
    {
        JsonElement manifest = FixtureFiles.ReadJson("map-info/manifest.json");
        JsonElement reference = FixtureFiles.ReadJson("map-info/reference.json");
        Assert.AreEqual(1, manifest.GetProperty("formatVersion").GetInt32());
        Assert.AreEqual(1, reference.GetProperty("formatVersion").GetInt32());
        Assert.AreEqual(manifest.GetProperty("reference").GetRawText(), reference.GetProperty("reference").GetRawText());
        JsonElement identity = manifest.GetProperty("reference");
        Assert.AreEqual("Battlenet_Client", identity.GetProperty("catalog").GetString());
        Assert.AreEqual("Battlenet::S2Map::Info", identity.GetProperty("rootType").GetString());
        Assert.AreEqual(96921, identity.GetProperty("schemaBuild").GetInt32());
        Assert.AreEqual("https://github.com/sc2-arcade-watcher/sc2-file-format-docs", identity.GetProperty("repository").GetString());
        Assert.AreEqual("47a4ad3951e36a66ecd78c12b98e0fd24a61e49f", identity.GetProperty("revision").GetString());
        Assert.AreEqual("f9bb77b4e09ba66d67dcd4e914123b9563455d41", identity.GetProperty("decoderGitBlobSha").GetString());
        Assert.AreEqual("bd1c8507581141c26dc95b447dd7376c9eab5512", identity.GetProperty("schemaGitBlobSha").GetString());
        JsonElement[] samples = manifest.GetProperty("samples").EnumerateArray().ToArray();
        CollectionAssert.AreEquivalent(ExpectedLabels,
            samples.Select(sample => sample.GetProperty("label").GetString()!).ToArray());
        CollectionAssert.AreEquivalent(samples.Select(sample => sample.GetProperty("file").GetString()!).ToArray(),
            Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "map-info"), "*.s2mi").Select(Path.GetFileName).ToArray());
        CollectionAssert.AreEquivalent(samples.Select(sample => sample.GetProperty("sha256").GetString()! + ".structure.json")
            .Concat(["manifest.json", "reference.json"]).ToArray(),
            Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "map-info"), "*.json").Select(Path.GetFileName).ToArray());
        Assert.AreEqual(4, reference.GetProperty("samples").GetArrayLength());
        foreach (JsonElement entry in samples)
        {
            JsonElement record = reference.GetProperty("samples").EnumerateArray()
                .Single(item => item.GetProperty("label").GetString() == entry.GetProperty("label").GetString());
            foreach (string field in new[] { "file", "sha256", "bytes", "trailingHex" })
            {
                Assert.AreEqual(entry.GetProperty(field).GetRawText(), record.GetProperty(field).GetRawText());
            }

            Assert.AreEqual("plain-bsn", entry.GetProperty("encoding").GetString());
            Assert.IsTrue(record.GetProperty("rawRoundtripWithSuffix").GetBoolean());
            Assert.IsTrue(record.GetProperty("namedJsonRoundtripWithSuffix").GetBoolean());
            Assert.AreEqual(record.GetProperty("bytes").GetInt32(), record.GetProperty("consumedBytes").GetInt32()
                + record.GetProperty("trailingHex").GetString()!.Length / 2);
            Assert.AreEqual(1, record.GetProperty("roots").GetArrayLength());
            JsonElement root = record.GetProperty("roots")[0];
            Assert.AreEqual(0, root.GetProperty("offset").GetInt32());
            Assert.AreEqual("Battlenet::S2Map::Info", root.GetProperty("type").GetString());
            Assert.AreEqual(record.GetProperty("consumedBytes").GetInt32(), root.GetProperty("end").GetInt32());
        }
    }

    /// <summary>Checks fixture integrity and every decoded field against unchanged pinned Python output.</summary>
    /// <param name="label">The preserved case label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void CompleteTreesAndMetadataMatchReference(string label)
    {
        JsonElement entry = FixtureFiles.ReadJson("map-info/manifest.json").GetProperty("samples")
            .EnumerateArray().Single(sample => sample.GetProperty("label").GetString() == label);
        JsonElement record = FixtureFiles.ReadJson("map-info/reference.json").GetProperty("samples")
            .EnumerateArray().Single(sample => sample.GetProperty("label").GetString() == label);
        string file = entry.GetProperty("file").GetString()!;
        byte[] bytes = FixtureFiles.ReadBytes("map-info/" + file);
        Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), bytes.Length);
        Assert.AreEqual(entry.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        Assert.AreEqual(entry.GetProperty("sha256").GetString() + ".s2mi", file);
        Assert.AreEqual(file[..2] + "/" + file[2..4] + "/" + file, entry.GetProperty("sourceRelativePath").GetString());
        JsonElement structure = record.GetProperty("structure");
        byte[] baseline = FixtureFiles.ReadBytes("map-info/" + structure.GetProperty("file").GetString());
        Assert.AreEqual(structure.GetProperty("bytes").GetInt32(), baseline.Length);
        Assert.AreEqual(structure.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(baseline)));
        using JsonDocument document = JsonDocument.Parse(baseline);
        JsonElement expected = document.RootElement.GetProperty("$roots")[0].GetProperty("value");
        JsonElement metadata = expected.GetProperty("InfoBase");
        string trailing = entry.GetProperty("trailingHex").GetString()!;
        MapInfoParseOptions options = new() { AllowLegacyTrailingByte = trailing.Length != 0 };
        using ChunkedReadStream stream = new(bytes, 7);
        foreach (MapInfo info in new[] { MapInfoParser.Parse(bytes, options), MapInfoParser.Parse(stream, options) })
        {
            Assert.AreEqual("Battlenet::S2Map::Info", info.Raw.TypeName);
            Assert.AreEqual(record.GetProperty("consumedBytes").GetInt32(), info.ConsumedBytes);
            Assert.AreEqual(trailing, Convert.ToHexStringLower(info.TrailingBytes.Span));
            Assert.IsTrue(info.InputBytes.Span.SequenceEqual(bytes));
            PublicBsnReferenceAssert.Matches(expected, info.Raw, bytes);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_handle").GetProperty("m_id").GetInt64()), info.Id);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_handle").GetProperty("m_version").GetInt64()), info.Version);
            Assert.AreEqual(metadata.GetProperty("m_name").GetString(), info.Name);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_mapSize").GetInt64()), info.MapSize);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_uploadTime").GetInt64()), info.UploadTime);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_createdTime").GetInt64()), info.CreatedTime);
            Assert.AreEqual(metadata.GetProperty("m_isMod").GetBoolean(), info.IsMod);
            Assert.AreEqual(metadata.GetProperty("m_isMelee").GetBoolean(), info.IsMelee);
            Assert.AreEqual(metadata.GetProperty("m_isLatestVersion").GetBoolean(), info.IsLatestVersion);
            Assert.AreEqual(metadata.GetProperty("m_isPrivate").GetBoolean(), info.IsPrivate);
            Assert.AreEqual(metadata.GetProperty("m_isLocked").GetBoolean(), info.IsLocked);
            Assert.AreEqual(metadata.GetProperty("m_mainLocale").GetString(), info.MainLocale?.ToString());
            Assert.AreEqual(metadata.GetProperty("m_labels").GetArrayLength(), info.Labels.Count);
            Assert.IsEmpty(info.ClusterChildren);
            Assert.IsNull(info.ClusterParent);
            Assert.AreEqual(new FourCC(0x73326D68), info.HeaderHandle?.Usage);
            Assert.AreEqual(metadata.GetProperty("m_headerCacheHandle").GetProperty("$hex").GetString(),
                Convert.ToHexStringLower(info.HeaderHandle!.Bytes!.Value.Span));
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_authorToonName"), info.AuthorToonName!, bytes);
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_authorToonHandle"), info.AuthorToonHandle!, bytes);
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_profileRecordAddress"), info.ProfileRecordAddress!, bytes);
            if (metadata.TryGetProperty("m_lastPublishTime", out JsonElement last))
            {
                Assert.AreEqual(new BigInteger(last.GetInt64()), info.LastPublishTime);
                Assert.AreEqual(new BigInteger(metadata.GetProperty("m_firstPublicPublishTime").GetInt64()), info.FirstPublicPublishTime);
                Assert.AreEqual(metadata.GetProperty("m_isExtensionMod").GetBoolean(), info.IsExtensionMod);
            }
            else
            {
                Assert.IsNull(info.LastPublishTime);
                Assert.IsNull(info.FirstPublicPublishTime);
                Assert.IsNull(info.IsExtensionMod);
                Assert.IsTrue(info.Raw.GetField("InfoBase")!.Fields!.Any(field => field.Tag == 10 && field.Name is null));
            }
        }

        Assert.AreEqual(bytes.Length, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
        if (trailing.Length != 0)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(bytes));
        }
    }

    /// <summary>Preserves unknown fields, duplicates, missing/zero values, raw clocks and all owned bytes.</summary>
    [TestMethod]
    public void PreservesRawValuesAndOwnsInput()
    {
        byte[] child = Struct((0, Number(42)), (1, Number(-7)));
        byte[] bytes = Struct((0, Struct((0, child), (1, Blob([1, 2, 3])),
            (2, Number(ulong.MaxValue)), (7, Blob([255, 0])), (9, [6, 0]),
            (13, [4, 1, 7, 255, 0, 0, 1]), (16, Number(0)),
            (17, Array([7, .. "ZZZZ"u8], [7, .. "ZZZZ"u8])),
            (20, [4, 1, .. Number(42)]), (21, Array(Number(42), Number(42))), (25, Number(-42)), (26, [4, 0]),
            (99, Number(-5)))), (1, [4, 1, .. Struct((0, Blob([65])), (1, Blob([66])))]), (99, Number(-7)));
        byte[] original = [.. bytes, 255];
        MapInfo info = MapInfoParser.Parse(original, new() { AllowLegacyTrailingByte = true });
        System.Array.Fill(original, (byte)0);
        Assert.IsTrue(info.Raw.WireBytes.Span.SequenceEqual(bytes));
        Assert.AreEqual((byte)255, info.TrailingBytes.Span[0]);
        Assert.AreEqual(new BigInteger(42), info.Id);
        Assert.AreEqual(new BigInteger(-7), info.Version);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), info.UploadTime);
        Assert.AreEqual(BigInteger.Zero, info.CreatedTime);
        Assert.AreEqual(new BigInteger(-42), info.LastPublishTime);
        Assert.IsNull(info.FirstPublicPublishTime);
        Assert.IsNull(info.Name);
        Assert.AreEqual("ff00", Convert.ToHexStringLower(info.NameBytes!.Value.Span));
        Assert.IsFalse(info.IsMod);
        Assert.IsNull(info.IsMelee);
        Assert.AreEqual(new FourCC(0xFF000001), info.MainLocale);
        Assert.IsNull(info.HeaderHandle!.Sha256);
        Assert.IsFalse(info.HeaderHandle.IsZero);
        Assert.AreEqual("010203", Convert.ToHexStringLower(info.HeaderHandle.Bytes!.Value.Span));
        Assert.AreEqual(2, info.Labels.Count);
        Assert.AreEqual(info.Labels[0].FourCC, info.Labels[1].FourCC);
        Assert.AreEqual(2, info.ClusterChildren.Count);
        Assert.IsTrue(info.ClusterChildren[0].WireBytes.Span.SequenceEqual(info.ClusterParent!.WireBytes.Span));
        Assert.AreEqual(new BigInteger(-7), info.Raw.Fields!.Single(field => field.Tag == 99).Value.Number);
        Assert.AreEqual(new BigInteger(-5), info.Raw.GetField("InfoBase")!.Fields!.Single(field => field.Tag == 99).Value.Number);
        Assert.AreEqual("41", Convert.ToHexStringLower(info.Raw.GetField("m_authorRealName")!.Child!.GetField("m_givenName")!.Bytes!.Value.Span));
        MapInfo empty = MapInfoParser.Parse(Struct(), new() { StrictSchemaBounds = true });
        Assert.IsNull(empty.Id);
        Assert.IsNull(empty.IsMod);
        Assert.IsNull(empty.HeaderHandle);
        Assert.IsNull(empty.NameBytes);
        Assert.IsEmpty(empty.Labels);
        Assert.IsEmpty(empty.ClusterChildren);
        Assert.Contains("InfoBase", empty.Raw.MissingFields);
    }

    /// <summary>Separates the explicit suffix policy from schema bounds and never accepts a second root.</summary>
    [TestMethod]
    public void LegacySuffixIsExplicitBoundedAndPreserved()
    {
        foreach (bool strict in new[] { false, true })
        {
            MapInfoParseOptions options = new() { AllowLegacyTrailingByte = true, StrictSchemaBounds = strict };
            foreach (byte value in new byte[] { 0, 116, 255 })
            {
                byte[] bytes = [.. Struct(), value];
                Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(bytes));
                using ChunkedReadStream stream = new(bytes, 1);
                MapInfo info = MapInfoParser.Parse(stream, options);
                Assert.AreEqual(2, info.ConsumedBytes);
                Assert.AreEqual(value, info.TrailingBytes.Span[0]);
                Assert.IsTrue(info.InputBytes.Span.SequenceEqual(bytes));
                Assert.IsFalse(stream.IsDisposed);
                Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(bytes, options with { MaxInputBytes = 2 }));
            }

            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(new byte[] { 5, 0, 0, 0 }, options));
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(new byte[] { 5, 0, 5, 0 }, options));
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(new byte[] { 5 }, options));
        }
    }

    /// <summary>Preserves zero/unknown cache handles and UTF-8 bytes with an independent strict policy.</summary>
    [TestMethod]
    public void TextAndHandlePoliciesPreserveOriginalValues()
    {
        byte[] handle = [255, 0, 1, 2, 0, 0, 0, 255, .. new byte[32]];
        MapInfo zero = MapInfoParser.Parse(Struct((0, Struct((1, Blob(handle))))));
        Assert.IsTrue(zero.HeaderHandle!.IsZero);
        Assert.AreEqual(new FourCC(0xFF000102), zero.HeaderHandle.Usage);
        Assert.AreEqual(new FourCC(255), zero.HeaderHandle.Region);
        Assert.AreEqual(new string('0', 64), zero.HeaderHandle.Sha256);
        byte[] invalid = Struct((0, Struct((7, Blob([255])))));
        Assert.IsNull(MapInfoParser.Parse(invalid).Name);
        Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(invalid, new() { StrictSchemaBounds = true }));
        Assert.AreEqual("", MapInfoParser.Parse(Struct((0, Struct((7, Blob([])))))).Name);
        Assert.AreEqual("é\0", MapInfoParser.Parse(Struct((0, Struct((7, Blob([195, 169, 0])))))).Name);
    }

    /// <summary>Uses the supplied stream's remaining bytes and retains an independent buffer after disposal.</summary>
    /// <param name="chunkSize">Maximum source read length.</param>
    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    [DataRow(81920)]
    public void StreamOwnershipAndPosition(int chunkSize)
    {
        byte[] data = Input();
        using ChunkedReadStream chunks = new(data, chunkSize);
        MapInfo header = MapInfoParser.Parse(chunks);
        Assert.AreEqual(data.Length, chunks.BytesRead);
        Assert.IsFalse(chunks.IsDisposed);
        chunks.Dispose();
        using MemoryStream stream = new([255, .. data]);
        stream.Position = 1;
        MapInfo positioned = MapInfoParser.Parse(stream, new() { MaxInputBytes = data.Length });
        Assert.AreEqual(stream.Length, stream.Position);
        Assert.IsTrue(stream.CanRead);
        System.Array.Fill(data, (byte)0);
        Assert.AreEqual(header.Name, positioned.Name);
        Assert.IsTrue(header.Raw.WireBytes.Span.SequenceEqual(positioned.Raw.WireBytes.Span));
    }

    /// <summary>Rejects truncated data, multiple roots, invalid tags, and unsupported container wrappers.</summary>
    [TestMethod]
    public void RejectsMalformedAndTrailingInput()
    {
        byte[] data = Input();
        byte[][] malformed = [[], [5], [255], [9, 0], [5, 2], [5, 1], data[..^1], [.. data, 0], [.. data, .. data], Container(data)];
        foreach (byte[] bytes in malformed)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(bytes));
            using ChunkedReadStream stream = new(bytes);
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(stream));
            Assert.IsFalse(stream.IsDisposed);
        }
    }

    /// <summary>Reads at most one excess byte on a size failure, including a zero-byte budget.</summary>
    [TestMethod]
    public void BoundsInputBeforeCopyingOrDecoding()
    {
        byte[] data = Input();
        Assert.AreEqual(data.Length, MapInfoParser.Parse(data, new() { MaxInputBytes = data.Length }).ConsumedBytes);
        foreach (int limit in new[] { 0, 16, data.Length - 1 })
        {
            MapInfoParseOptions options = new() { MaxInputBytes = limit };
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(data, options));
            using ChunkedReadStream stream = new(data, int.MaxValue);
            Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(stream, options));
            Assert.AreEqual(limit + 1, stream.BytesRead);
            Assert.IsFalse(stream.IsDisposed);
        }
    }

    /// <summary>Every public resource limit reaches both input paths independently of schema policy.</summary>
    /// <param name="option">The resource budget to exhaust.</param>
    /// <param name="strict">Whether schema bounds are enabled.</param>
    [TestMethod]
    [DataRow(0, false)]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    [DataRow(4, false)]
    [DataRow(0, true)]
    [DataRow(1, true)]
    [DataRow(2, true)]
    [DataRow(3, true)]
    [DataRow(4, true)]
    public void EnforcesDecoderBudgets(int option, bool strict)
    {
        MapInfoParseOptions options = option switch
        {
            0 => new() { MaxDepth = 0 },
            1 => new() { MaxNodes = 1 },
            2 => new() { MaxCollectionLength = 1 },
            3 => new() { MaxBlobBytes = 1 },
            _ => new() { MaxVarintBytes = 1 },
        };
        options = options with { StrictSchemaBounds = strict };
        byte[] bytes = Input();
        Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(bytes, options));
        using ChunkedReadStream stream = new(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => MapInfoParser.Parse(stream, options));
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Invalid settings fail before reading source bytes.</summary>
    /// <param name="option">The invalid option case.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    public void InvalidOptionsDoNotRead(int option)
    {
        MapInfoParseOptions options = option switch
        {
            0 => new() { MaxInputBytes = -1 },
            1 => new() { MaxDepth = -1 },
            2 => new() { MaxDepth = 129 },
            3 => new() { MaxNodes = 0 },
            4 => new() { MaxCollectionLength = -1 },
            5 => new() { MaxBlobBytes = -1 },
            6 => new() { MaxVarintBytes = 0 },
            _ => new() { MaxVarintBytes = 129 },
        };
        using ChunkedReadStream stream = new(Input());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MapInfoParser.Parse(stream, options));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MapInfoParser.Parse(Input(), options));
        Assert.AreEqual(0, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Retains source I/O exception identity and stream ownership, and checks unreadable/null inputs.</summary>
    [TestMethod]
    public void HandlesSourceFailures()
    {
        IOException expected = new("source failure");
        using ChunkedReadStream stream = new([], failure: expected);
        Assert.AreSame(expected, Assert.ThrowsExactly<IOException>(() => MapInfoParser.Parse(stream)));
        Assert.IsFalse(stream.IsDisposed);
        stream.Dispose();
        Assert.ThrowsExactly<ArgumentException>(() => MapInfoParser.Parse(stream));
        Assert.ThrowsExactly<ArgumentNullException>(() => MapInfoParser.Parse((Stream)null!));
    }


    private static byte[] Input() => FixtureFiles.ReadBytes("map-info/0004e8a9117988bd8691a6e990ddf68effab5fbd87f3b13124d5bb7c0971af2e.s2mi");

    private static byte[] Blob(byte[] data) => [2, .. Number(data.Length).AsSpan(1), .. data];
}

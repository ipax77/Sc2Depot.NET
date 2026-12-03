using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Validates public S2MH decoding against preserved references and synthetic boundary cases.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MapHeaderParserTests
{
    /// <summary>Gets each unchanged S10 header.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("map-headers/manifest.json")
        .GetProperty("samples").EnumerateArray().Select(sample => new object[] { sample.GetProperty("label").GetString()! });

    /// <summary>Compares every public node, byte span and metadata view through both input overloads.</summary>
    /// <param name="label">The preserved case label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void CompletePublicTreesMatchUnchangedReference(string label)
    {
        JsonElement entry = Entry(label);
        byte[] bytes = FixtureFiles.ReadBytes("map-headers/" + entry.GetProperty("file").GetString());
        JsonElement expected = FixtureFiles.ReadJson("map-headers/" + entry.GetProperty("sha256").GetString() + ".structure.json")
            .GetProperty("$roots")[0].GetProperty("value");
        using ChunkedReadStream stream = new(bytes, 7);
        foreach (MapHeader header in new[] { MapHeaderParser.Parse(bytes), MapHeaderParser.Parse(stream) })
        {
            Assert.AreEqual(bytes.Length, header.ConsumedBytes);
            Assert.AreEqual("Battlenet::S2Map::Header", header.Raw.TypeName);
            PublicBsnReferenceAssert.Matches(expected, header.Raw, bytes);
            JsonElement metadata = expected.GetProperty("m_bnet");
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_handle").GetProperty("m_id").GetInt64()), header.Id);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_handle").GetProperty("m_version").GetInt64()), header.Version);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_mapNamespace").GetInt64()), header.MapNamespace);
            Assert.AreEqual(metadata.GetProperty("m_name").GetString(), header.FileName);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_defaultVariantIndex").GetInt64()), header.DefaultVariantIndex);
            Assert.AreEqual(metadata.GetProperty("m_variants").GetArrayLength(), header.Variants.Count);
            Assert.AreEqual(metadata.GetProperty("m_extraDependencies").GetArrayLength(), header.Dependencies.Count);
            Assert.AreEqual(metadata.GetProperty("m_definitions").GetArrayLength(), header.AttributeDefinitions.Count);
            Assert.AreEqual(metadata.GetProperty("m_resultDefinitions").GetArrayLength(), header.ResultDefinitions.Count);
            for (int index = 0; index < header.ResultDefinitions.Count; index++)
            {
                PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_resultDefinitions")[index], header.ResultDefinitions[index], bytes);
            }

            Assert.IsNotNull(header.ArchiveHandle);
            string handle = metadata.GetProperty("m_archiveCacheHandle").GetProperty("$hex").GetString()!;
            Assert.AreEqual(handle, Convert.ToHexStringLower(header.ArchiveHandle.Bytes!.Value.Span));
            Assert.AreEqual(new FourCC(0x73326D61), header.ArchiveHandle.Usage);
            Assert.AreEqual(handle[16..], header.ArchiveHandle.Sha256);
            Assert.IsFalse(header.ArchiveHandle.IsZero);
            Assert.AreEqual(metadata.GetProperty("m_locales").GetArrayLength(), header.Localization.Locales.Count);
            Assert.AreEqual(metadata.GetProperty("m_workingSet").GetProperty("m_locales").GetArrayLength(), header.WorkingSetLocalization.Locales.Count);
            Assert.AreEqual(new BigInteger(1), header.NameReference?.Id);
            Assert.AreEqual(new BigInteger(2), header.DescriptionReference?.Id);
            JsonElement size = metadata.GetProperty("m_size");
            Assert.AreEqual(size.ValueKind == JsonValueKind.Null ? (BigInteger?)null : size.GetProperty("m_horizontal").GetInt64(), header.Width);
            Assert.AreEqual(size.ValueKind == JsonValueKind.Null ? (BigInteger?)null : size.GetProperty("m_vertical").GetInt64(), header.Height);
        }

        Assert.AreEqual(bytes.Length, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Retains missing fields, explicit optional absence, duplicates, unknown data and invalid text without narrowing.</summary>
    [TestMethod]
    public void PreservesRawValuesAndOwnsInput()
    {
        byte[] dependency = Struct((0, Number(42)), (1, Number(-7)));
        byte[] data = Struct((0, Struct(
            (0, Struct((0, Number(ulong.MaxValue)), (1, Number(-7)))),
            (1, Blob([255, 0])), (2, Blob([1, 2, 3])), (9, [4, 0]), (12, Number(999)),
            (13, Array(Struct(), Struct())), (14, Array(dependency, dependency)))), (99, Number(-42)));
        MapHeader header = MapHeaderParser.Parse(data);
        byte[] original = data.ToArray();
        System.Array.Fill(data, (byte)0);
        Assert.IsTrue(header.Raw.WireBytes.Span.SequenceEqual(original));
        Assert.AreEqual(new BigInteger(ulong.MaxValue), header.Id);
        Assert.AreEqual(new BigInteger(-7), header.Version);
        Assert.IsNull(header.FileName);
        Assert.AreEqual("ff00", Convert.ToHexStringLower(header.FileNameBytes!.Value.Span));
        Assert.AreEqual(new BigInteger(999), header.DefaultVariantIndex);
        Assert.AreEqual(2, header.Variants.Count);
        Assert.AreEqual(2, header.Dependencies.Count);
        Assert.IsTrue(header.Dependencies[0].WireBytes.Span.SequenceEqual(header.Dependencies[1].WireBytes.Span));
        Assert.AreEqual(new BigInteger(-42), header.Raw.Fields!.Single(field => field.Tag == 99).Value.Number);
        Assert.IsNull(header.ArchiveHandle!.Sha256);
        Assert.IsNull(header.ArchiveHandle.Region);
        Assert.IsFalse(header.ArchiveHandle.IsZero);
        Assert.AreEqual("010203", Convert.ToHexStringLower(header.ArchiveHandle.Bytes!.Value.Span));
        Assert.IsNull(header.Width);
        Assert.AreEqual("Optional", header.Raw.GetField("m_bnet")!.GetField("m_size")!.TypeKind);
        Assert.Contains("m_tileset", header.Raw.GetField("m_bnet")!.MissingFields);
        Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(original, new() { StrictSchemaBounds = true }));
        MapHeader empty = MapHeaderParser.Parse(Struct(), new() { StrictSchemaBounds = true });
        Assert.IsNull(empty.Id);
        Assert.IsNull(empty.FileName);
        Assert.IsNull(empty.ArchiveHandle);
        Assert.IsEmpty(empty.ResultDefinitions);
        Assert.Contains("m_bnet", empty.Raw.MissingFields);
    }

    /// <summary>Preserves unknown usage/region codes and distinguishes malformed handles from a zero hash.</summary>
    [TestMethod]
    public void PreservesZeroAndUnknownCacheHandles()
    {
        byte[] bytes = [255, 0, 1, 2, 0, 0, 0, 255, .. new byte[32]];
        MapHeader header = MapHeaderParser.Parse(Struct((0, Struct((2, Blob(bytes))))));
        Assert.AreEqual(new FourCC(0xFF000102), header.ArchiveHandle!.Usage);
        Assert.AreEqual(new FourCC(255), header.ArchiveHandle.Region);
        Assert.AreEqual(new string('0', 64), header.ArchiveHandle.Sha256);
        Assert.IsTrue(header.ArchiveHandle.IsZero);
    }

    /// <summary>Invalid UTF-8 is preserved leniently and rejected when strict schema checks are requested.</summary>
    [TestMethod]
    public void StringPolicyDoesNotInventReplacementCharacters()
    {
        byte[] invalid = Struct((0, Struct((1, Blob([255])))));
        Assert.IsNull(MapHeaderParser.Parse(invalid).FileName);
        Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(invalid, new() { StrictSchemaBounds = true }));
        Assert.AreEqual("", MapHeaderParser.Parse(Struct((0, Struct((1, Blob([])))))).FileName);
        Assert.AreEqual("é\0", MapHeaderParser.Parse(Struct((0, Struct((1, Blob([195, 169, 0])))))).FileName);
    }

    /// <summary>Keeps header and working-set locales separate, including duplicate locales and zero file slots.</summary>
    [TestMethod]
    public void LocalizationPreservesTablesAndUsesOnlyCallerSuppliedResources()
    {
        byte[] handle = [.. "s2ml"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[] locale = Struct((0, [7, .. "enUS"u8]), (1, Array(Blob(new byte[40]), Blob(handle))));
        byte[] reference = Struct((1, Number(1)), (2, Number(1)));
        // StringReference uses tag 1 = file index, tag 2 = string ID.
        byte[] working = Struct((0, reference), (5, Number(999)), (8, Array(locale, locale)));
        MapHeader header = MapHeaderParser.Parse(Struct((0, Struct((4, working), (8, Array())))));
        Assert.IsEmpty(header.Localization.Locales);
        Assert.AreEqual(2, header.WorkingSetLocalization.Locales.Count);
        Assert.AreEqual(1, header.WorkingSetLocalization.Locales[1].Index);
        Assert.AreEqual(1, header.WorkingSetLocalization.Locales[0].Files[1].Index);
        Assert.IsTrue(header.WorkingSetLocalization.Locales[0].Files[0].IsZero);
        Assert.AreEqual(new BigInteger(999), header.WorkingSet!.GetField("m_specialScope")!.Enum!.Value);
        Assert.IsNull(header.WorkingSet.GetField("m_specialScope")!.Enum!.Name);
        using MemoryStream xml = new("<Locale region=\"enUS\"><e id=\"1\">Test title</e></Locale>"u8.ToArray());
        S2mlStringTable table = S2mlStringTable.Parse(xml);
        SummaryLocalizedString title = header.WorkingSetLocalization.Resolve(header.NameReference!, [new(0x656E5553)], file =>
        {
            Assert.AreEqual(Convert.ToHexStringLower(handle.AsSpan(8)), file.Sha256);
            return table;
        });
        Assert.AreEqual("Test title", title.Text);
        Assert.AreEqual(0, title.Locale!.Index);
        SummaryLocalizedString absent = header.Localization.Resolve(header.NameReference!, [new(0x656E5553)], _ =>
            throw new InvalidOperationException("Empty header table must not call a resolver."));
        Assert.IsNull(absent.Text);
        Assert.AreSame(header.NameReference, absent.Reference);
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
        MapHeader header = MapHeaderParser.Parse(chunks);
        Assert.AreEqual(data.Length, chunks.BytesRead);
        Assert.IsFalse(chunks.IsDisposed);
        chunks.Dispose();
        using MemoryStream stream = new([255, .. data]);
        stream.Position = 1;
        MapHeader positioned = MapHeaderParser.Parse(stream, new() { MaxInputBytes = data.Length });
        Assert.AreEqual(stream.Length, stream.Position);
        Assert.IsTrue(stream.CanRead);
        System.Array.Fill(data, (byte)0);
        Assert.AreEqual(header.FileName, positioned.FileName);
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
            Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(bytes));
            using ChunkedReadStream stream = new(bytes);
            Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(stream));
            Assert.IsFalse(stream.IsDisposed);
        }
    }

    /// <summary>Reads at most one excess byte on a size failure, including a zero-byte budget.</summary>
    [TestMethod]
    public void BoundsInputBeforeCopyingOrDecoding()
    {
        byte[] data = Input();
        Assert.AreEqual(data.Length, MapHeaderParser.Parse(data, new() { MaxInputBytes = data.Length }).ConsumedBytes);
        foreach (int limit in new[] { 0, 16, data.Length - 1 })
        {
            MapHeaderParseOptions options = new() { MaxInputBytes = limit };
            Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(data, options));
            using ChunkedReadStream stream = new(data, int.MaxValue);
            Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(stream, options));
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
        MapHeaderParseOptions options = option switch
        {
            0 => new() { MaxDepth = 0 },
            1 => new() { MaxNodes = 1 },
            2 => new() { MaxCollectionLength = 1 },
            3 => new() { MaxBlobBytes = 1 },
            _ => new() { MaxVarintBytes = 1 },
        };
        options = options with { StrictSchemaBounds = strict };
        byte[] bytes = Input();
        Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(bytes, options));
        using ChunkedReadStream stream = new(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => MapHeaderParser.Parse(stream, options));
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
        MapHeaderParseOptions options = option switch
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
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MapHeaderParser.Parse(stream, options));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MapHeaderParser.Parse(Input(), options));
        Assert.AreEqual(0, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Retains source I/O exception identity and stream ownership, and checks unreadable/null inputs.</summary>
    [TestMethod]
    public void HandlesSourceFailures()
    {
        IOException expected = new("source failure");
        using ChunkedReadStream stream = new([], failure: expected);
        Assert.AreSame(expected, Assert.ThrowsExactly<IOException>(() => MapHeaderParser.Parse(stream)));
        Assert.IsFalse(stream.IsDisposed);
        stream.Dispose();
        Assert.ThrowsExactly<ArgumentException>(() => MapHeaderParser.Parse(stream));
        Assert.ThrowsExactly<ArgumentNullException>(() => MapHeaderParser.Parse((Stream)null!));
    }

    private static JsonElement Entry(string label) => FixtureFiles.ReadJson("map-headers/manifest.json")
        .GetProperty("samples").EnumerateArray().Single(sample => sample.GetProperty("label").GetString() == label);

    private static byte[] Input() => FixtureFiles.ReadBytes("map-headers/" + Entry("eu-small-mod").GetProperty("file").GetString());

    private static byte[] Blob(byte[] data) => [2, .. Number(data.Length).AsSpan(1), .. data];
}

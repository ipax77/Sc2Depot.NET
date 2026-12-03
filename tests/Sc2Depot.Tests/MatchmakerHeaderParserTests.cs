using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Validates S2QH reference trees, ownership, raw fidelity and resource policies.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MatchmakerHeaderParserTests
{
    private static readonly string[] ExpectedLabels = ["eu-smallest", "us-large-map-pool", "commander-settings", "eu-tournament"];

    /// <summary>Gets the four preserved reference cases.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("matchmaker-headers/manifest.json")
        .GetProperty("samples").EnumerateArray().Select(sample => new object[] { sample.GetProperty("label").GetString()! });

    /// <summary>Requires the complete corpus, reference identity and recorded boundaries without regenerating evidence.</summary>
    [TestMethod]
    public void PreservedCorpusInventoryAndIdentityMatch()
    {
        JsonElement manifest = FixtureFiles.ReadJson("matchmaker-headers/manifest.json");
        JsonElement reference = FixtureFiles.ReadJson("matchmaker-headers/reference.json");
        Assert.AreEqual(1, manifest.GetProperty("formatVersion").GetInt32());
        Assert.AreEqual(1, reference.GetProperty("formatVersion").GetInt32());
        Assert.AreEqual(manifest.GetProperty("reference").GetRawText(), reference.GetProperty("reference").GetRawText());
        JsonElement identity = manifest.GetProperty("reference");
        Assert.AreEqual("Battlenet_Client", identity.GetProperty("catalog").GetString());
        Assert.AreEqual("Battlenet::MatchMaker::Header", identity.GetProperty("rootType").GetString());
        Assert.AreEqual(96921, identity.GetProperty("schemaBuild").GetInt32());
        Assert.AreEqual("https://github.com/sc2-arcade-watcher/sc2-file-format-docs", identity.GetProperty("repository").GetString());
        Assert.AreEqual("47a4ad3951e36a66ecd78c12b98e0fd24a61e49f", identity.GetProperty("revision").GetString());
        Assert.AreEqual("f9bb77b4e09ba66d67dcd4e914123b9563455d41", identity.GetProperty("decoderGitBlobSha").GetString());
        Assert.AreEqual("bd1c8507581141c26dc95b447dd7376c9eab5512", identity.GetProperty("schemaGitBlobSha").GetString());
        JsonElement[] samples = manifest.GetProperty("samples").EnumerateArray().ToArray();
        CollectionAssert.AreEquivalent(ExpectedLabels,
            samples.Select(sample => sample.GetProperty("label").GetString()!).ToArray());
        CollectionAssert.AreEquivalent(samples.Select(sample => sample.GetProperty("file").GetString()!).ToArray(),
            Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-headers"), "*.s2qh").Select(Path.GetFileName).ToArray());
        CollectionAssert.AreEquivalent(samples.Select(sample => sample.GetProperty("sha256").GetString()! + ".structure.json")
            .Concat(["manifest.json", "reference.json"]).ToArray(),
            Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-headers"), "*.json").Select(Path.GetFileName).ToArray());
        Assert.AreEqual(4, reference.GetProperty("samples").GetArrayLength());
        foreach (JsonElement entry in samples)
        {
            JsonElement record = reference.GetProperty("samples").EnumerateArray()
                .Single(item => item.GetProperty("label").GetString() == entry.GetProperty("label").GetString());
            foreach (string field in new[] { "file", "sha256", "bytes" })
            {
                Assert.AreEqual(entry.GetProperty(field).GetRawText(), record.GetProperty(field).GetRawText());
            }

            Assert.AreEqual("plain-bsn", entry.GetProperty("encoding").GetString());
            Assert.IsTrue(record.GetProperty("rawRoundtrip").GetBoolean());
            Assert.IsTrue(record.GetProperty("namedJsonRoundtrip").GetBoolean());
            Assert.AreEqual(record.GetProperty("bytes").GetInt32(), record.GetProperty("consumedBytes").GetInt32()
                + record.GetProperty("trailingHex").GetString()!.Length / 2);
            Assert.AreEqual(1, record.GetProperty("roots").GetArrayLength());
            JsonElement root = record.GetProperty("roots")[0];
            Assert.AreEqual(0, root.GetProperty("offset").GetInt32());
            Assert.AreEqual("Battlenet::MatchMaker::Header", root.GetProperty("type").GetString());
            Assert.AreEqual(record.GetProperty("consumedBytes").GetInt32(), root.GetProperty("end").GetInt32());
        }
    }

    /// <summary>Compares every real tree and its typed metadata through both owned input paths.</summary>
    /// <param name="label">The preserved fixture label.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void CompleteTreesAndMetadataMatchReference(string label)
    {
        JsonElement entry = Entry(label);
        JsonElement record = FixtureFiles.ReadJson("matchmaker-headers/reference.json").GetProperty("samples")
            .EnumerateArray().Single(sample => sample.GetProperty("label").GetString() == label);
        string file = entry.GetProperty("file").GetString()!;
        byte[] bytes = FixtureFiles.ReadBytes("matchmaker-headers/" + file);
        Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), bytes.Length);
        Assert.AreEqual(entry.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        Assert.AreEqual(entry.GetProperty("sha256").GetString() + ".s2qh", file);
        Assert.AreEqual(file[..2] + "/" + file[2..4] + "/" + file, entry.GetProperty("sourceRelativePath").GetString());
        JsonElement structure = record.GetProperty("structure");
        byte[] baseline = FixtureFiles.ReadBytes("matchmaker-headers/" + structure.GetProperty("file").GetString());
        Assert.AreEqual(structure.GetProperty("bytes").GetInt32(), baseline.Length);
        Assert.AreEqual(structure.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(baseline)));
        using JsonDocument document = JsonDocument.Parse(baseline);
        JsonElement expected = document.RootElement.GetProperty("$roots")[0].GetProperty("value");
        JsonElement metadata = expected.GetProperty("HeaderBase");
        JsonElement handle = expected.GetProperty("m_handle");
        using ChunkedReadStream stream = new(bytes, 7);
        foreach (MatchmakerHeader header in new[] { MatchmakerHeaderParser.Parse(bytes), MatchmakerHeaderParser.Parse(stream) })
        {
            Assert.AreEqual("Battlenet::MatchMaker::Header", header.Raw.TypeName);
            Assert.AreEqual(bytes.Length, header.ConsumedBytes);
            PublicBsnReferenceAssert.Matches(expected, header.Raw, bytes);
            Assert.AreEqual(new BigInteger(handle.GetProperty("m_id").GetInt64()), header.Id);
            Assert.AreEqual(new BigInteger(handle.GetProperty("m_version").GetInt64()), header.Version);
            Assert.AreEqual(new BigInteger(handle.GetProperty("m_region").GetInt64()), header.Region);
            Assert.AreEqual(handle.GetProperty("m_programId").GetString(), header.ProgramId?.ToString());
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_teamSize").GetInt64()), header.TeamSize);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_teamCount").GetInt64()), header.TeamCount);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_computerTeamCount").GetInt64()), header.ComputerTeamCount);
            Assert.AreEqual(new BigInteger(metadata.GetProperty("m_uiSortOrder").GetInt64()), header.UiSortOrder);
            Assert.AreEqual(metadata.GetProperty("m_premadeTeamsAttribute").GetString(), header.PremadeTeamsAttribute?.ToString());
            Assert.AreEqual(metadata.GetProperty("m_active").GetBoolean(), header.IsActive);
            Assert.AreEqual(metadata.GetProperty("m_isCountsTowardPopularity").GetBoolean(), header.CountsTowardPopularity);
            Assert.AreEqual(metadata.GetProperty("m_allowsArrangedTeams").GetBoolean(), header.AllowsArrangedTeams);
            Assert.AreEqual(metadata.GetProperty("m_locales").GetArrayLength(), header.Localization.Locales.Count);
            Assert.AreEqual(new FourCC(0x7332716C), header.Localization.Locales[0].Files[0].Usage);
            Assert.AreEqual(expected.GetProperty("m_maps").GetArrayLength(), header.Maps.Count);
            Assert.AreEqual(entry.GetProperty("observed").GetProperty("mapCount").GetInt32(), header.Maps.Count);
            for (int index = 0; index < header.Maps.Count; index++)
            {
                PublicBsnReferenceAssert.Matches(expected.GetProperty("m_maps")[index], header.Maps[index], bytes);
            }

            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_name"), header.NameReference!.Raw, bytes);
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_shortName"), header.ShortNameReference!.Raw, bytes);
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_description"), header.DescriptionReference!.Raw, bytes);
            PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_tournamentConfig"), header.TournamentConfiguration!, bytes);
            if (metadata.GetProperty("m_alliedCommanderSettings").ValueKind != JsonValueKind.Null)
            {
                PublicBsnReferenceAssert.Matches(metadata.GetProperty("m_alliedCommanderSettings"), header.AlliedCommanderSettings!, bytes);
            }
            else
            {
                Assert.IsNull(header.AlliedCommanderSettings);
            }
        }

        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Preserves unknown fields, numeric extremes, duplicate lists and unresolved S2QL slots.</summary>
    [TestMethod]
    public void PreservesSparseUnknownAndRepeatedData()
    {
        byte[] handle = [.. "s2ql"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[] locale = Struct((0, [7, .. "enUS"u8]), (1, Array(Blob(new byte[40]), Blob(handle), Blob([255]))));
        byte[] reference = Struct((1, Number(1)), (2, Number(999)));
        byte[] map = Struct((99, Number(-42)));
        byte[] bytes = Struct((0, Struct((2, Array(locale, locale)), (4, reference),
            (8, Number(ulong.MaxValue)), (14, Array([7, 255, 0, 0, 1], [7, 255, 0, 0, 1])),
            (16, [6, 0]), (38, [4, 0]))),
            (2, Struct((0, Number(999)), (1, [7, 255, 0, 0, 1]), (3, Number(ulong.MaxValue)), (4, Number(-7)))),
            (3, Array(map, map)), (99, Blob([255])));
        MatchmakerHeader header = MatchmakerHeaderParser.Parse(bytes);
        byte[] original = bytes.ToArray();
        System.Array.Fill(bytes, (byte)0);
        Assert.IsTrue(header.Raw.WireBytes.Span.SequenceEqual(original));
        Assert.AreEqual(new BigInteger(ulong.MaxValue), header.Id);
        Assert.AreEqual(new BigInteger(-7), header.Version);
        Assert.AreEqual(new BigInteger(999), header.Region);
        Assert.AreEqual(new FourCC(0xFF000001), header.ProgramId);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), header.TeamSize);
        Assert.AreEqual(false, header.IsActive);
        Assert.IsNull(header.TeamCount);
        Assert.IsNull(header.AlliedCommanderSettings);
        Assert.AreEqual(2, header.Maps.Count);
        Assert.AreEqual(new BigInteger(-42), header.Maps[1].Fields![0].Value.Number);
        Assert.AreEqual(2, header.Tags.Count);
        Assert.AreEqual(new FourCC(0xFF000001), header.Tags[1].FourCC);
        Assert.IsNull(header.Raw.Fields![3].Name);
        Assert.AreEqual(2, header.Localization.Locales.Count);
        Assert.AreEqual(1, header.Localization.Locales[1].Index);
        Assert.AreEqual(1, header.Localization.Locales[0].Files[1].Index);
        Assert.IsTrue(header.Localization.Locales[0].Files[0].IsZero);
        Assert.IsNull(header.Localization.Locales[0].Files[2].Sha256);
        SummaryLocalizedString unresolved = header.Localization.Resolve(header.NameReference!, [new(0x656E5553)], _ =>
            throw new InvalidOperationException("S2QL must not be resolved as S2ML."));
        Assert.IsNull(unresolved.Text);
        Assert.AreEqual(new BigInteger(999), unresolved.Reference.Id);
        Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(original, new() { StrictSchemaBounds = true }));
        MatchmakerHeader empty = MatchmakerHeaderParser.Parse(Struct(), new() { StrictSchemaBounds = true });
        Assert.IsNull(empty.Id);
        Assert.IsNull(empty.IsActive);
        Assert.IsNull(empty.NameReference);
        Assert.IsEmpty(empty.Maps);
        Assert.Contains("HeaderBase", empty.Raw.MissingFields);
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
        MatchmakerHeader header = MatchmakerHeaderParser.Parse(chunks);
        Assert.AreEqual(data.Length, chunks.BytesRead);
        Assert.IsFalse(chunks.IsDisposed);
        chunks.Dispose();
        using MemoryStream stream = new([255, .. data]);
        stream.Position = 1;
        MatchmakerHeader positioned = MatchmakerHeaderParser.Parse(stream, new() { MaxInputBytes = data.Length });
        Assert.AreEqual(stream.Length, stream.Position);
        Assert.IsTrue(stream.CanRead);
        System.Array.Fill(data, (byte)0);
        Assert.AreEqual(header.Id, positioned.Id);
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
            Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(bytes));
            using ChunkedReadStream stream = new(bytes);
            Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(stream));
            Assert.IsFalse(stream.IsDisposed);
        }
    }

    /// <summary>Reads at most one excess byte on a size failure, including a zero-byte budget.</summary>
    [TestMethod]
    public void BoundsInputBeforeCopyingOrDecoding()
    {
        byte[] data = Input();
        Assert.AreEqual(data.Length, MatchmakerHeaderParser.Parse(data, new() { MaxInputBytes = data.Length }).ConsumedBytes);
        foreach (int limit in new[] { 0, 16, data.Length - 1 })
        {
            MatchmakerHeaderParseOptions options = new() { MaxInputBytes = limit };
            Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(data, options));
            using ChunkedReadStream stream = new(data, int.MaxValue);
            Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(stream, options));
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
        MatchmakerHeaderParseOptions options = option switch
        {
            0 => new() { MaxDepth = 0 },
            1 => new() { MaxNodes = 1 },
            2 => new() { MaxCollectionLength = 1 },
            3 => new() { MaxBlobBytes = 1 },
            _ => new() { MaxVarintBytes = 1 },
        };
        options = options with { StrictSchemaBounds = strict };
        byte[] bytes = Input();
        Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(bytes, options));
        using ChunkedReadStream stream = new(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => MatchmakerHeaderParser.Parse(stream, options));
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
        MatchmakerHeaderParseOptions options = option switch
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
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MatchmakerHeaderParser.Parse(stream, options));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => MatchmakerHeaderParser.Parse(Input(), options));
        Assert.AreEqual(0, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Retains source I/O exception identity and stream ownership, and checks unreadable/null inputs.</summary>
    [TestMethod]
    public void HandlesSourceFailures()
    {
        IOException expected = new("source failure");
        using ChunkedReadStream stream = new([], failure: expected);
        Assert.AreSame(expected, Assert.ThrowsExactly<IOException>(() => MatchmakerHeaderParser.Parse(stream)));
        Assert.IsFalse(stream.IsDisposed);
        stream.Dispose();
        Assert.ThrowsExactly<ArgumentException>(() => MatchmakerHeaderParser.Parse(stream));
        Assert.ThrowsExactly<ArgumentNullException>(() => MatchmakerHeaderParser.Parse((Stream)null!));
    }

    private static JsonElement Entry(string label) => FixtureFiles.ReadJson("matchmaker-headers/manifest.json")
        .GetProperty("samples").EnumerateArray().Single(sample => sample.GetProperty("label").GetString() == label);

    private static byte[] Input() => FixtureFiles.ReadBytes("matchmaker-headers/" + Entry("eu-smallest").GetProperty("file").GetString());

    private static byte[] Blob(byte[] data) => [2, .. Number(data.Length).AsSpan(1), .. data];
}

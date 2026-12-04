using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Checks real S2QL evidence and explicit, lossless string resolution.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MatchmakerLocalizationTests
{
    private static readonly FourCC English = new(0x656E5553);
    private static readonly FourCC German = new(0x64654445);

    /// <summary>Gets each preserved queue/locale association.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("matchmaker-localization/manifest.json")
        .GetProperty("files").EnumerateArray().Select(entry => new object[] { entry.GetProperty("sha256").GetString()! });

    /// <summary>The preserved corpus contains both locales for each of the four original headers.</summary>
    [TestMethod]
    public void FixtureInventoryIsComplete()
    {
        JsonElement[] entries = FixtureFiles.ReadJson("matchmaker-localization/manifest.json").GetProperty("files").EnumerateArray().ToArray();
        Assert.HasCount(8, entries);
        Assert.AreEqual(8, entries.Select(entry => entry.GetProperty("sha256").GetString()).Distinct(StringComparer.Ordinal).Count());
        Assert.HasCount(8, Directory.GetFiles(Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-localization"), "*.s2ql"));
        string[] locales = ["deDE", "enUS"];
        foreach (JsonElement header in FixtureFiles.ReadJson("matchmaker-headers/manifest.json").GetProperty("samples").EnumerateArray())
        {
            string? filename = header.GetProperty("file").GetString();
            CollectionAssert.AreEquivalent(locales, entries.Where(entry => entry.GetProperty("header").GetString() == filename)
                .Select(entry => entry.GetProperty("locale").GetString()).ToArray());
        }
    }

    /// <summary>Verifies every real string and all three resolved header references against preserved XML expectations.</summary>
    /// <param name="sha">Expected content hash.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void RealStringsAndHeaderLinksMatch(string sha)
    {
        JsonElement manifest = FixtureFiles.ReadJson("matchmaker-localization/manifest.json");
        JsonElement entry = manifest.GetProperty("files").EnumerateArray().Single(item => item.GetProperty("sha256").GetString() == sha);
        byte[] expectedBytes = FixtureFiles.ReadBytes("matchmaker-localization/expected.json");
        Assert.AreEqual(manifest.GetProperty("expectedSha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(expectedBytes)));
        using JsonDocument expectedDocument = JsonDocument.Parse(expectedBytes);
        JsonElement expected = expectedDocument.RootElement.GetProperty(sha);
        byte[] data = FixtureFiles.ReadBytes("matchmaker-localization/" + sha + ".s2ql");
        Assert.AreEqual(sha, Convert.ToHexStringLower(SHA256.HashData(data)));
        Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), data.Length);
        using ChunkedReadStream stream = new(data, 1);
        S2qlStringTable table = S2qlStringTable.Parse(stream);
        Assert.IsFalse(stream.IsDisposed);
        Assert.AreEqual(entry.GetProperty("locale").GetString(), table.Locale);
        Assert.AreEqual(expected.EnumerateObject().Count(), table.Entries.Count);
        foreach (JsonProperty property in expected.EnumerateObject())
        {
            Assert.AreEqual(property.Value.GetString(), table.Entries[BigInteger.Parse(property.Name, CultureInfo.InvariantCulture)]);
        }

        MatchmakerHeader header = MatchmakerHeaderParser.Parse(FixtureFiles.ReadBytes("matchmaker-headers/" + entry.GetProperty("header").GetString()));
        SummaryLocale locale = header.Localization.Locales[entry.GetProperty("localeIndex").GetInt32()];
        SummaryStringFile file = locale.Files[entry.GetProperty("fileIndex").GetInt32()];
        Assert.AreEqual(table.Locale, locale.Code?.ToString());
        Assert.AreEqual(sha, file.Sha256);
        Assert.AreEqual(entry.GetProperty("handle").GetString(), Convert.ToHexStringLower(file.HandleBytes!.Value.Span));
        MatchmakerHeaderStrings strings = header.ResolveStrings([locale.Code!.Value], requested =>
        {
            Assert.AreSame(file, requested);
            return table;
        });
        SummaryLocalizedString[] results = [strings.Name!, strings.ShortName!, strings.Description!];
        SummaryStringReference[] references = [header.NameReference!, header.ShortNameReference!, header.DescriptionReference!];
        for (int index = 0; index < results.Length; index++)
        {
            Assert.AreSame(references[index], results[index].Reference);
            Assert.AreEqual(table.Entries[references[index].Id!.Value], results[index].Text);
            Assert.AreSame(locale, results[index].Locale);
            Assert.AreSame(file, results[index].File);
        }

        Assert.IsNull(header.Localization.Resolve(header.NameReference!, [locale.Code.Value], _ => throw new AssertFailedException()).Text);
    }

    /// <summary>Fallback skips invalid slots and missing IDs without shifting original positions.</summary>
    [TestMethod]
    public void FallbackPreservesSlotsAndDuplicateLocales()
    {
        byte[] valid = [2, 80, .. "s2ql"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[] wrong = [2, 80, .. "s2ml"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[][] firstFiles = [[2, 80, .. new byte[40]], [2, 2, 255], wrong, valid];
        S2qlStringTable missing = Table("<locale><e id='2'>unused</e></locale>");
        S2qlStringTable empty = Table("<locale locale='not-inferred'><e id='1'/></locale>");
        for (int slot = 0; slot < firstFiles.Length; slot++)
        {
            MatchmakerHeader header = Header(slot, 1, Locale("deDE", firstFiles), Locale("enUS", valid, valid, valid, valid));
            int calls = 0;
            SummaryLocalizedString result = header.Localization.ResolveS2ql(header.NameReference!, [German, English], _ =>
                ++calls == 1 && slot == 3 ? missing : empty);
            Assert.AreEqual(slot == 3 ? 2 : 1, calls);
            Assert.AreEqual(string.Empty, result.Text);
            Assert.AreEqual(English, result.Locale?.Code);
            Assert.AreEqual(slot, result.File?.Index);
            Assert.AreSame(header.NameReference, result.Reference);
        }

        MatchmakerHeader duplicate = Header(0, 1, Locale("enUS", valid), Locale("enUS", valid));
        int attempts = 0;
        SummaryLocalizedString second = duplicate.Localization.ResolveS2ql(duplicate.NameReference!, [English], _ => ++attempts == 1 ? null : empty);
        Assert.AreEqual(1, second.Locale?.Index);
        IOException expected = new("resolver failure");
        Assert.AreSame(expected, Assert.ThrowsExactly<IOException>(() => duplicate.ResolveStrings([English], _ => throw expected)));
        Assert.IsNull(duplicate.ResolveStrings([], _ => throw new AssertFailedException()).Name?.Text);
    }

    /// <summary>Absent references and incomplete or extreme indices never invoke a resolver.</summary>
    [TestMethod]
    public void MissingReferencesAndInvalidIndicesStayUnresolved()
    {
        MatchmakerHeader absent = MatchmakerHeaderParser.Parse(Struct());
        Assert.IsNull(absent.ResolveStrings([English], _ => throw new AssertFailedException()).Name);
        foreach (BigInteger index in new BigInteger[] { -1, 0, ulong.MaxValue })
        {
            MatchmakerHeader header = Header(index, 1, Locale("enUS"));
            SummaryLocalizedString result = header.Localization.ResolveS2ql(header.NameReference!, [English], _ => throw new AssertFailedException());
            Assert.AreSame(header.NameReference, result.Reference);
            Assert.IsNull(result.Text);
            Assert.IsNull(result.Locale);
            Assert.IsNull(result.File);
        }

        MatchmakerHeader incomplete = MatchmakerHeaderParser.Parse(Struct((0, Struct((4, Struct())))));
        Assert.IsNull(incomplete.ResolveStrings([English], _ => throw new AssertFailedException()).Name?.Text);
        Assert.ThrowsExactly<ArgumentNullException>(() => absent.ResolveStrings(null!, _ => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => absent.ResolveStrings([], null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => absent.Localization.ResolveS2ql(null!, [], _ => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => incomplete.Localization.ResolveS2ql(incomplete.NameReference!, null!, _ => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => incomplete.Localization.ResolveS2ql(incomplete.NameReference!, [], null!));
    }

    private static S2qlStringTable Table(string xml)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
        return S2qlStringTable.Parse(stream);
    }

    private static byte[] Locale(string code, params byte[][] files) => Struct((0, [7, .. Encoding.ASCII.GetBytes(code)]), (1, Array(files)));

    private static MatchmakerHeader Header(BigInteger index, BigInteger id, params byte[][] locales) =>
        MatchmakerHeaderParser.Parse(Struct((0, Struct((2, Array(locales)), (4, Struct((1, Number(index)), (2, Number(id))))))));
}

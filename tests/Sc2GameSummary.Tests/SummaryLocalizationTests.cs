using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sc2GameSummary.Tests.Fixtures;
using static Sc2GameSummary.Tests.Fixtures.SummaryWireFixture;

namespace Sc2GameSummary.Tests;

/// <summary>Checks real localization evidence, stable indices, explicit fallback, and bounded XML input.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class SummaryLocalizationTests
{
    private static readonly FourCC English = new(0x656E5553);
    private static readonly FourCC German = new(0x64654445);

    /// <summary>Checks every string against both pinned Python and independently parsed XML expectations.</summary>
    [TestMethod]
    public void RealTablesMatchVerifiedReference()
    {
        JsonElement manifest = FixtureFiles.ReadJson("localization/manifest.json");
        JsonElement tables = FixtureFiles.ReadJson("views/expected.json").GetProperty("tables");
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(manifest.GetProperty("sourceSummary").GetString() + ".s2gs"));
        foreach (JsonElement entry in manifest.GetProperty("files").EnumerateArray())
        {
            string sha = entry.GetProperty("sha256").GetString()!;
            byte[] data = FixtureFiles.ReadBytes("localization/" + sha + ".s2ml");
            Assert.AreEqual(sha, Convert.ToHexStringLower(SHA256.HashData(data)));
            Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), data.Length);
            SummaryLocale locale = summary.Localization.Locales.Single(locale => locale.Code?.ToString() == entry.GetProperty("locale").GetString());
            SummaryStringFile file = locale.Files[entry.GetProperty("fileIndex").GetInt32()];
            Assert.AreEqual(entry.GetProperty("handle").GetString(), Convert.ToHexStringLower(file.HandleBytes!.Value.Span));
            Assert.AreEqual(sha, file.Sha256);
            Assert.AreEqual("s2ml", file.Usage?.ToString());
            Assert.AreEqual("\0\0EU", file.Region?.ToString());
            Assert.IsFalse(file.IsZero);
            using MemoryStream stream = new(data);
            S2mlStringTable table = S2mlStringTable.Parse(stream);
            Assert.IsTrue(stream.CanRead);
            Assert.AreEqual(entry.GetProperty("locale").GetString(), table.Locale);
            JsonElement expected = tables.GetProperty(sha);
            Assert.AreEqual(expected.EnumerateObject().Count(), table.Entries.Count);
            foreach (JsonProperty text in expected.EnumerateObject())
            {
                Assert.AreEqual(text.Value.GetString(), table.Entries[BigInteger.Parse(text.Name, CultureInfo.InvariantCulture)]);
            }
        }
    }

    /// <summary>German zero handles do not shift the English title at slot twelve.</summary>
    [TestMethod]
    public void RealMapTitleResolvesWithSourceAndExplicitFallback()
    {
        JsonElement manifest = FixtureFiles.ReadJson("localization/manifest.json");
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(manifest.GetProperty("sourceSummary").GetString() + ".s2gs"));
        Assert.IsNotNull(summary.MapNameReference);
        Assert.AreEqual(new BigInteger(12), summary.MapNameReference.FileIndex);
        SummaryLocale german = summary.Localization.Locales.Single(locale => locale.Code == German);
        Assert.AreEqual(13, german.Files.Count);
        Assert.IsTrue(german.Files[12].IsZero);
        int calls = 0;
        SummaryLocalizedString result = summary.Localization.Resolve(summary.MapNameReference, [German, English], file =>
        {
            calls++;
            using MemoryStream stream = new(FixtureFiles.ReadBytes("localization/" + file.Sha256 + ".s2ml"));
            return S2mlStringTable.Parse(stream);
        });
        Assert.AreEqual(1, calls);
        Assert.AreEqual("Direct Strike", result.Text);
        Assert.AreEqual(English, result.Locale?.Code);
        Assert.AreEqual(12, result.File?.Index);
        Assert.AreSame(summary.MapNameReference, result.Reference);
        SummaryLocalizedString unresolved = summary.Localization.Resolve(summary.MapNameReference, [German], _ => throw new AssertFailedException());
        Assert.IsNull(unresolved.Text);
        Assert.IsNull(unresolved.File);
        Assert.AreSame(summary.MapNameReference, unresolved.Reference);
    }

    /// <summary>All locale and file positions match the original structural reference in every summary.</summary>
    /// <param name="label">The fixture label.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    public void PreservesEveryLocaleAndSlot(string label)
    {
        JsonElement reference = FixtureFiles.Reference(label);
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file")));
        JsonElement locales = FixtureFiles.ReadJson("reference/" + FixtureFiles.RequiredString(reference, "sha256") + ".structure.json")
            .GetProperty("$roots")[0].GetProperty("value").GetProperty("m_workingSet").GetProperty("m_locales");
        Assert.AreEqual(locales.GetArrayLength(), summary.Localization.Locales.Count);
        for (int index = 0; index < locales.GetArrayLength(); index++)
        {
            SummaryLocale locale = summary.Localization.Locales[index];
            Assert.AreEqual(index, locale.Index);
            Assert.AreEqual(locales[index].GetProperty("m_locale").GetString(), locale.Code?.ToString());
            JsonElement files = locales[index].GetProperty("m_stringFileTable");
            Assert.AreEqual(files.GetArrayLength(), locale.Files.Count);
            for (int slot = 0; slot < files.GetArrayLength(); slot++)
            {
                Assert.AreEqual(slot, locale.Files[slot].Index);
                Assert.AreEqual(files[slot].GetProperty("$hex").GetString(), Convert.ToHexStringLower(locale.Files[slot].HandleBytes!.Value.Span));
            }
        }
    }

    /// <summary>Missing IDs/files, duplicate locales, malformed handles and empty strings remain distinguishable.</summary>
    [TestMethod]
    public void ResolutionPreservesGapsAndUsesCallerOrder()
    {
        byte[] valid = [2, 80, .. "s2ml"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[] zero = [2, 80, .. new byte[40]];
        byte[] bad = [2, 2, 255];
        byte[] wrongUsage = [2, 80, .. "s2gs"u8, 0, 0, 69, 85, .. Enumerable.Repeat((byte)1, 32)];
        byte[] german = Locale("deDE", zero, bad, wrongUsage, valid);
        byte[] english = Locale("enUS", valid, valid, valid, valid);
        S2mlStringTable missingId = ParseXml("<Locale><e id='2'>unused</e></Locale>");
        S2mlStringTable text = ParseXml("<Locale><e id='1'></e></Locale>");
        for (int slot = 0; slot < 4; slot++)
        {
            GameSummary summary = LocalizedSummary(slot, 1, german, english, english);
            Assert.IsNotNull(summary.MapNameReference);
            int calls = 0;
            SummaryLocalizedString result = summary.Localization.Resolve(summary.MapNameReference, [new(0), German, English], _ =>
            {
                calls++;
                return slot == 3 && calls == 1 ? missingId : text;
            });
            Assert.AreEqual(string.Empty, result.Text);
            Assert.AreEqual(English, result.Locale?.Code);
            Assert.AreEqual(slot, result.File?.Index);
            Assert.AreEqual(slot == 3 ? 2 : 1, calls);
            Assert.IsNull(summary.Localization.Locales[0].Files[1].Sha256);
        }

        GameSummary duplicate = LocalizedSummary(0, 1, english, english);
        Assert.IsNotNull(duplicate.MapNameReference);
        int attempts = 0;
        SummaryLocalizedString second = duplicate.Localization.Resolve(duplicate.MapNameReference, [English], _ => ++attempts == 1 ? null : text);
        Assert.AreEqual(1, second.Locale?.Index);
        Assert.ThrowsExactly<IOException>(() => duplicate.Localization.Resolve(duplicate.MapNameReference, [English], _ => throw new IOException()));
    }

    /// <summary>Invalid or incomplete indices remain unresolved without calling the resolver.</summary>
    [TestMethod]
    public void MissingAndOutOfRangeReferencesStayUnresolved()
    {
        foreach (BigInteger index in new BigInteger[] { -1, 0, ulong.MaxValue })
        {
            GameSummary summary = LocalizedSummary(index, 1, Locale("enUS"));
            Assert.IsNotNull(summary.MapNameReference);
            SummaryLocalizedString result = summary.Localization.Resolve(summary.MapNameReference, [English], _ => throw new AssertFailedException());
            Assert.AreSame(summary.MapNameReference, result.Reference);
            Assert.IsNull(result.Text);
        }

        GameSummary incomplete = GameSummaryParser.Parse(Container([.. Struct((6, Struct((0, Struct())))), .. Struct(), .. Struct()]));
        Assert.IsNotNull(incomplete.MapNameReference);
        Assert.IsNull(incomplete.Localization.Resolve(incomplete.MapNameReference, [English], _ => throw new AssertFailedException()).Text);
        Assert.IsEmpty(incomplete.Localization.Locales);
    }

    /// <summary>XML decoding is single-pass and retains text whitespace, Unicode, CDATA, and empty values.</summary>
    [TestMethod]
    public void XmlTextAndStreamOwnershipArePreserved()
    {
        const string xml = "<Locale region='enUS'><e id='0'> ü &amp;lt;br&amp;gt; &#x1F680; </e><e id='1'><![CDATA[<br>]]></e><e id='2'/></Locale>";
        using MemoryStream stream = new(Encoding.UTF8.GetBytes("prefix" + xml));
        stream.Position = 6;
        S2mlStringTable table = S2mlStringTable.Parse(stream, xml.Length + 10, 3);
        Assert.IsTrue(stream.CanRead);
        Assert.AreEqual(" ü &lt;br&gt; 🚀 ", table.Entries[0]);
        Assert.AreEqual("<br>", table.Entries[1]);
        Assert.AreEqual(string.Empty, table.Entries[2]);
        Assert.IsEmpty(ParseXml("<Locale/>").Entries);
        using ChunkedReadStream shortReads = new(Encoding.UTF8.GetBytes(xml));
        Assert.AreEqual(3, S2mlStringTable.Parse(shortReads).Entries.Count);
    }

    /// <summary>Malformed, ambiguous and externally resolving XML is rejected without closing input.</summary>
    /// <param name="xml">Invalid document.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("<other/>")]
    [DataRow("<Locale><e id='1'>x</e>")]
    [DataRow("<Locale><e id='1'>x</e><e id='01'>y</e></Locale>")]
    [DataRow("<Locale><e>x</e></Locale>")]
    [DataRow("<Locale><e id='-1'>x</e></Locale>")]
    [DataRow("<Locale><e id='4294967296'>x</e></Locale>")]
    [DataRow("<Locale><e id='1'><b>x</b></e></Locale>")]
    [DataRow("<Locale/><Locale/>")]
    [DataRow("<Locale xmlns='unknown'/>")]
    [DataRow("<!DOCTYPE Locale [<!ENTITY x SYSTEM 'file:///unavailable'>]><Locale><e id='1'>&x;</e></Locale>")]
    public void RejectsInvalidXml(string xml)
    {
        using MemoryStream source = new(Encoding.UTF8.GetBytes(xml));
        Assert.ThrowsExactly<InvalidDataException>(() => S2mlStringTable.Parse(source));
        Assert.IsTrue(source.CanRead);
    }

    /// <summary>Both resource limits are enforced, including exact successful boundaries.</summary>
    [TestMethod]
    public void XmlLimitsAreEnforced()
    {
        const string xml = "<Locale><e id='1'>text</e></Locale>";
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
        Assert.AreEqual(1, S2mlStringTable.Parse(stream, xml.Length, 1).Entries.Count);
        stream.Position = 0;
        Assert.ThrowsExactly<InvalidDataException>(() => S2mlStringTable.Parse(stream, xml.Length - 1));
        stream.Position = 0;
        Assert.ThrowsExactly<InvalidDataException>(() => S2mlStringTable.Parse(stream, maximumEntries: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => S2mlStringTable.Parse(stream, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => S2mlStringTable.Parse(stream, maximumEntries: -1));
        Assert.ThrowsExactly<ArgumentNullException>(() => S2mlStringTable.Parse(null!));
    }

    /// <summary>Source failures retain their identity and ownership; unreadable sources fail before parsing.</summary>
    [TestMethod]
    public void XmlSourceFailuresPreserveOwnership()
    {
        IOException expected = new("source failure");
        using ChunkedReadStream failing = new([], failure: expected);
        IOException actual = Assert.ThrowsExactly<IOException>(() => S2mlStringTable.Parse(failing));
        Assert.AreSame(expected, actual);
        Assert.IsFalse(failing.IsDisposed);
        using MemoryStream closed = new();
        closed.Close();
        Assert.ThrowsExactly<ArgumentException>(() => S2mlStringTable.Parse(closed));
    }

    private static S2mlStringTable ParseXml(string xml)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
        return S2mlStringTable.Parse(stream);
    }

    private static byte[] Locale(string code, params byte[][] files) => Struct((0, [7, .. Encoding.ASCII.GetBytes(code)]), (1, Array(files)));

    private static GameSummary LocalizedSummary(BigInteger index, BigInteger id, params byte[][] locales) =>
        GameSummaryParser.Parse(Container([.. Struct((6, Struct((0, Struct((1, Number(index)), (2, Number(id)))), (8, Array(locales))))),
            .. Struct(), .. Struct()]));
}

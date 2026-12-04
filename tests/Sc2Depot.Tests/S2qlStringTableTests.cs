using System.Diagnostics.CodeAnalysis;
using System.Text;
using Sc2Depot.Tests.Fixtures;

namespace Sc2Depot.Tests;

/// <summary>Checks bounded S2QL XML, exact text and caller stream ownership.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class S2qlStringTableTests
{
    /// <summary>XML decoding is single-pass and retains text whitespace, Unicode, CDATA, and empty values.</summary>
    [TestMethod]
    public void XmlTextAndStreamOwnershipArePreserved()
    {
        const string xml = "<locale locale='enUS'><e id='0'> ü &amp;lt;br&amp;gt; &#x1F680; </e><e id='1'><![CDATA[<br>]]></e><e id='2'/></locale>";
        using MemoryStream stream = new(Encoding.UTF8.GetBytes("prefix" + xml));
        stream.Position = 6;
        S2qlStringTable table = S2qlStringTable.Parse(stream, xml.Length + 10, 3);
        Assert.IsTrue(stream.CanRead);
        Assert.AreEqual(" ü &lt;br&gt; 🚀 ", table.Entries[0]);
        Assert.AreEqual("<br>", table.Entries[1]);
        Assert.AreEqual(string.Empty, table.Entries[2]);
        Assert.IsEmpty(ParseXml("<locale/>").Entries);
        using ChunkedReadStream shortReads = new(Encoding.UTF8.GetBytes(xml));
        Assert.AreEqual(3, S2qlStringTable.Parse(shortReads).Entries.Count);
    }

    /// <summary>Malformed, ambiguous and externally resolving XML is rejected without closing input.</summary>
    /// <param name="xml">Invalid document.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("<other/>")]
    [DataRow("<Locale region='enUS'/>")]
    [DataRow("<locale><other/></locale>")]
    [DataRow("<locale><e id='+1'/></locale>")]
    [DataRow("<locale><e id=' 1'/></locale>")]
    [DataRow("<locale><e id='1' xmlns='unknown'/></locale>")]
    [DataRow("<locale/>trailing")]
    [DataRow("<locale><e id='1'>x</e>")]
    [DataRow("<locale><e id='1'>x</e><e id='01'>y</e></locale>")]
    [DataRow("<locale><e>x</e></locale>")]
    [DataRow("<locale><e id='-1'>x</e></locale>")]
    [DataRow("<locale><e id='4294967296'>x</e></locale>")]
    [DataRow("<locale><e id='1'><b>x</b></e></locale>")]
    [DataRow("<locale/><locale/>")]
    [DataRow("<locale xmlns='unknown'/>")]
    [DataRow("<!DOCTYPE locale [<!ENTITY x SYSTEM 'file:///unavailable'>]><locale><e id='1'>&x;</e></locale>")]
    public void RejectsInvalidXml(string xml)
    {
        using MemoryStream source = new(Encoding.UTF8.GetBytes(xml));
        Assert.ThrowsExactly<InvalidDataException>(() => S2qlStringTable.Parse(source));
        Assert.IsTrue(source.CanRead);
    }

    /// <summary>Both resource limits are enforced, including exact successful boundaries.</summary>
    [TestMethod]
    public void XmlLimitsAreEnforced()
    {
        const string xml = "<locale><e id='1'>text</e></locale>";
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
        Assert.AreEqual(1, S2qlStringTable.Parse(stream, xml.Length, 1).Entries.Count);
        stream.Position = 0;
        Assert.ThrowsExactly<InvalidDataException>(() => S2qlStringTable.Parse(stream, xml.Length - 1));
        stream.Position = 0;
        Assert.ThrowsExactly<InvalidDataException>(() => S2qlStringTable.Parse(stream, maximumEntries: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => S2qlStringTable.Parse(stream, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => S2qlStringTable.Parse(stream, maximumEntries: -1));
        Assert.ThrowsExactly<ArgumentNullException>(() => S2qlStringTable.Parse(null!));
    }

    /// <summary>Source failures retain their identity and ownership; unreadable sources fail before parsing.</summary>
    [TestMethod]
    public void XmlSourceFailuresPreserveOwnership()
    {
        IOException expected = new("source failure");
        using ChunkedReadStream failing = new([], failure: expected);
        IOException actual = Assert.ThrowsExactly<IOException>(() => S2qlStringTable.Parse(failing));
        Assert.AreSame(expected, actual);
        Assert.IsFalse(failing.IsDisposed);
        using MemoryStream closed = new();
        closed.Close();
        Assert.ThrowsExactly<ArgumentException>(() => S2qlStringTable.Parse(closed));
    }

    /// <summary>Maximum unsigned IDs, absent locale attributes and XML newline rules remain explicit.</summary>
    [TestMethod]
    public void PreservesIdBoundaryAndXmlTextRules()
    {
        S2qlStringTable table = ParseXml("<?xml version='1.0'?><locale><!--comment--><e id='4294967295'>a\r\nb\rc</e><?ignored value?></locale>");
        Assert.IsNull(table.Locale);
        Assert.AreEqual("a\nb\nc", table.Entries[uint.MaxValue]);
        using MemoryStream empty = new("<locale/>"u8.ToArray());
        Assert.IsEmpty(S2qlStringTable.Parse(empty, maximumEntries: 0).Entries);
    }

    private static S2qlStringTable ParseXml(string xml)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
        return S2qlStringTable.Parse(stream);
    }
}

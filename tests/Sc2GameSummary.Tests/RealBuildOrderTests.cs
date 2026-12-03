using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2GameSummary.Bsn;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Validates an unchanged public co-op fixture against two independent decoders and semantic implementations.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class RealBuildOrderTests
{
    /// <summary>Checks the public source's content address and every downloaded localization file.</summary>
    [TestMethod]
    public void PreservedInputsMatchProvenance()
    {
        JsonElement manifest = FixtureFiles.ReadJson("build-order/manifest.json");
        byte[] summary = ReadSummary();
        Assert.AreEqual(30667, summary.Length);
        Assert.AreEqual(manifest.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(summary)));
        Assert.AreEqual("382b19359d9031ffbc1efe3cda211c8a91fabd09", manifest.GetProperty("revision").GetString());
        Assert.AreEqual("test_s2gs/lotv.s2gs", manifest.GetProperty("originalPath").GetString());
        foreach (JsonElement entry in manifest.GetProperty("stringFiles").EnumerateArray())
        {
            byte[] data = FixtureFiles.ReadBytes("build-order/" + entry.GetProperty("file").GetString());
            Assert.AreEqual(entry.GetProperty("bytes").GetInt32(), data.Length);
            Assert.AreEqual(entry.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(data)));
        }
    }

    /// <summary>All 17 roots match the preserved schema tree, independent root boundaries, and exact consumption.</summary>
    [TestMethod]
    public void EntireRealStructureMatchesReference()
    {
        S2gsStructure structure = S2gsStructuralReader.Read(ReadSummary());
        JsonElement roots = FixtureFiles.ReadJson("build-order/structure.json").GetProperty("$roots");
        JsonElement evidence = FixtureFiles.ReadJson("build-order/expected.json");
        JsonElement spans = evidence.GetProperty("roots");
        Assert.AreEqual(17, structure.Roots.Length);
        Assert.AreEqual(17, roots.GetArrayLength());
        Assert.AreEqual(17, spans.GetArrayLength());
        Assert.AreEqual(219213, structure.Payload.Length);
        Assert.AreEqual(structure.Payload.Length, structure.ConsumedBytes);
        Assert.AreEqual(evidence.GetProperty("inflatedSha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(structure.Payload.Span)));
        for (int index = 0; index < structure.Roots.Length; index++)
        {
            BsnNode root = structure.Roots[index];
            Assert.AreEqual(spans[index].GetProperty("offset").GetInt32(), root.Offset);
            Assert.AreEqual(spans[index].GetProperty("end").GetInt32(), root.End);
            Assert.AreEqual(spans[index].GetProperty("type").GetString(), root.Type?.Name);
            BsnReferenceAssert.Matches(roots[index].GetProperty("value"), root, structure.Payload, $"realBuild.roots[{index}]");
        }
    }

    /// <summary>Every event matches independently decoded source fields, sc2reader semantics, and direct S2ML labels.</summary>
    /// <param name="useStream">Whether to exercise the stream entry point.</param>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AllRealBuildEventsMatchIndependentEvidence(bool useStream)
    {
        byte[] bytes = ReadSummary();
        using MemoryStream input = new(bytes);
        GameSummary summary = useStream ? GameSummaryParser.Parse(input) : GameSummaryParser.Parse(bytes);
        Assert.IsTrue(input.CanRead);
        JsonElement expected = FixtureFiles.ReadJson("build-order/expected.json");
        Dictionary<string, S2mlStringTable> tables = LoadTables(summary);
        string? Resolve(SummaryStringReference reference) => summary.Localization.Resolve(reference,
            [new(0x656E5553)], file => tables.GetValueOrDefault(file.Sha256!)).Text;
        Assert.IsNotNull(summary.MapNameReference);
        Assert.AreEqual("Oblivion Express", Resolve(summary.MapNameReference));
        Assert.AreEqual(new BigInteger(expected.GetProperty("endTime").GetInt64()), summary.EndTime);

        SummaryStatisticViews views = summary.Statistics.CreateViews();
        Assert.AreEqual(2, views.BuildOrders.Count);
        Assert.AreEqual(128, views.BuildOrders.Sum(build => build.Entries.Count));
        Dictionary<(int Root, int Instance, int Slot, int Sample), JsonElement> sourceEvents = expected.GetProperty("events")
            .EnumerateArray().ToDictionary(item => (item.GetProperty("rootIndex").GetInt32(), item.GetProperty("instanceIndex").GetInt32(),
                item.GetProperty("slot").GetInt32(), item.GetProperty("sampleIndex").GetInt32()));
        foreach (SummaryBuildOrder build in views.BuildOrders)
        {
            Assert.AreEqual(64, build.Entries.Count);
            Assert.AreEqual(64, build.OrderedEntries.Count);
            JsonElement ordered = expected.GetProperty("build").GetProperty(build.Slot.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual(64, ordered.GetArrayLength());
            for (int index = 0; index < build.OrderedEntries.Count; index++)
            {
                SummaryBuildOrderEntry entry = build.OrderedEntries[index];
                JsonElement display = ordered[index];
                Assert.AreEqual(new StatisticKey(display.GetProperty("handle")[0].GetInt64(), display.GetProperty("handle")[1].GetInt64()), entry.Statistic.Key);
                Assert.AreEqual(new BigInteger(display.GetProperty("supply").GetInt64()), entry.Supply);
                Assert.AreEqual((ushort)display.GetProperty("cap").GetInt32(), entry.SupplyCap);
                Assert.AreEqual((ushort)display.GetProperty("order").GetInt32(), entry.SequenceNumber);
                Assert.AreEqual(new BigInteger(display.GetProperty("time").GetInt64()), entry.Sample.Time);
                Assert.AreEqual(new BigInteger(display.GetProperty("clock").GetInt64()), entry.WholeGameSeconds);
                SummaryStringReference? name = entry.Statistic.Definitions.Single().TextReference;
                Assert.IsNotNull(name);
                Assert.AreEqual(display.GetProperty("name").GetString(), Resolve(name));
                Assert.AreEqual(build.Slot, entry.Series.Slot);
                Assert.AreSame(summary.ResultPlayers[build.Slot], entry.Series.ResultPlayer);
            }

            foreach (SummaryBuildOrderEntry entry in build.Entries)
            {
                (int, int, int, int) position = (entry.Instance.RootIndex, entry.Instance.Index, build.Slot, entry.Sample.Index);
                Assert.IsTrue(sourceEvents.Remove(position, out JsonElement source));
                Assert.AreEqual(new StatisticKey(source.GetProperty("namespace").GetInt64(), source.GetProperty("id").GetInt64()), entry.Statistic.Key);
                Assert.AreEqual(new BigInteger(source.GetProperty("value").GetInt64()), entry.Sample.Value);
                Assert.AreEqual(new BigInteger(source.GetProperty("maximum").GetInt64()), entry.Sample.MaximumValue);
                Assert.AreEqual(new BigInteger(source.GetProperty("time").GetInt64()), entry.Sample.Time);
                Assert.AreSame(entry.Instance.PlayerValues[build.Slot].Samples[entry.Sample.Index], entry.Sample);
            }
        }

        Assert.IsEmpty(sourceEvents);
        // Independently published assertion in sc2reader's test_a_LotV_s2gs.
        SummaryStringReference? first = views.BuildOrders[0].OrderedEntries[0].Statistic.Definitions.Single().TextReference;
        Assert.IsNotNull(first);
        Assert.AreEqual("Probe", Resolve(first));
    }

    private static byte[] ReadSummary()
    {
        JsonElement manifest = FixtureFiles.ReadJson("build-order/manifest.json");
        return FixtureFiles.ReadBytes("build-order/" + manifest.GetProperty("file").GetString());
    }

    private static Dictionary<string, S2mlStringTable> LoadTables(GameSummary summary)
    {
        JsonElement manifest = FixtureFiles.ReadJson("build-order/manifest.json");
        SummaryLocale locale = summary.Localization.Locales.Single(locale => locale.Code?.ToString() == "enUS");
        Dictionary<string, S2mlStringTable> tables = [];
        foreach (JsonElement entry in manifest.GetProperty("stringFiles").EnumerateArray())
        {
            SummaryStringFile file = locale.Files[entry.GetProperty("fileIndex").GetInt32()];
            Assert.AreEqual(entry.GetProperty("handle").GetString(), Convert.ToHexStringLower(file.HandleBytes!.Value.Span));
            using MemoryStream stream = new(FixtureFiles.ReadBytes("build-order/" + entry.GetProperty("file").GetString()));
            tables.Add(entry.GetProperty("sha256").GetString()!, S2mlStringTable.Parse(stream));
        }

        return tables;
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2GameSummary.Tests.Fixtures;
using static Sc2GameSummary.Tests.Fixtures.SummaryWireFixture;

namespace Sc2GameSummary.Tests;

/// <summary>Checks richer views against pinned semantic evidence and adversarial wire relationships.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class SummaryStatisticViewsTests
{
    /// <summary>Real localized score rows and every graph point match the separate pinned reference output.</summary>
    [TestMethod]
    public void RealLocalizedViewsMatchReference()
    {
        JsonElement manifest = FixtureFiles.ReadJson("localization/manifest.json");
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(manifest.GetProperty("sourceSummary").GetString() + ".s2gs"));
        Dictionary<string, S2mlStringTable> tables = [];
        foreach (JsonElement entry in manifest.GetProperty("files").EnumerateArray())
        {
            string sha = entry.GetProperty("sha256").GetString()!;
            using MemoryStream stream = new(FixtureFiles.ReadBytes("localization/" + sha + ".s2ml"));
            tables.Add(sha, S2mlStringTable.Parse(stream));
        }

        string? Label(SummaryStatisticDefinition definition) => definition.TextReference is SummaryStringReference reference
            ? summary.Localization.Resolve(reference, [new(0x64654445), new(0x656E5553)], file => tables.GetValueOrDefault(file.Sha256!)).Text : null;

        SummaryStatisticViews views = summary.Statistics.CreateViews();
        JsonElement expected = FixtureFiles.ReadJson("views/expected.json").GetProperty("real");
        AssertScore(summary.Statistics, views, expected.GetProperty("score"), Label);
        AssertGraphs(views, expected.GetProperty("graphs"), statistic => Label(statistic.Definitions.Single())!);
        Assert.AreEqual(4, views.Graphs.Count);
        Assert.IsEmpty(views.BuildOrders);
    }

    /// <summary>A separate synthetic binary checked by Python establishes clock/pair decoding and build sorting.</summary>
    [TestMethod]
    public void SyntheticSemanticFixtureMatchesReference()
    {
        byte[] bytes = FixtureFiles.ReadBytes("views/synthetic.s2gs");
        JsonElement expected = FixtureFiles.ReadJson("views/expected.json").GetProperty("synthetic");
        Assert.AreEqual(expected.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        GameSummary summary = GameSummaryParser.Parse(bytes);
        SummaryStatisticViews views = summary.Statistics.CreateViews();
        AssertScore(summary.Statistics, views, expected.GetProperty("score"), _ => null);
        AssertGraphs(views, expected.GetProperty("graphs"), statistic => FormattableString.Invariant($"{statistic.Key.Namespace}/{statistic.Key.Id}"));
        SummaryBuildOrder build = views.BuildOrders.Single();
        Assert.AreEqual(1, build.Slot);
        Assert.AreEqual(new BigInteger(9), build.Entries[0].Statistic.Key.Id);
        JsonElement events = expected.GetProperty("build").GetProperty("1");
        Assert.AreEqual(events.GetArrayLength(), build.OrderedEntries.Count);
        for (int index = 0; index < events.GetArrayLength(); index++)
        {
            SummaryBuildOrderEntry actual = build.OrderedEntries[index];
            JsonElement value = events[index];
            Assert.AreEqual(Key(value.GetProperty("handle")), actual.Statistic.Key);
            Assert.AreEqual(new BigInteger(value.GetProperty("supply").GetInt32()), actual.Supply);
            Assert.AreEqual((ushort)value.GetProperty("cap").GetInt32(), actual.SupplyCap);
            Assert.AreEqual((ushort)value.GetProperty("order").GetInt32(), actual.SequenceNumber);
            Assert.AreEqual(new BigInteger(value.GetProperty("time").GetInt32()), actual.Sample.Time);
            Assert.AreEqual(new BigInteger(value.GetProperty("clock").GetInt32()), actual.WholeGameSeconds);
            Assert.AreSame(summary.ResultPlayers[1], actual.Series.ResultPlayer);
            Assert.AreSame(actual.Instance.PlayerValues[1].Samples[0], actual.Sample);
        }
    }

    /// <summary>All original parent edges and order hints remain accessible across all real fixtures.</summary>
    /// <param name="label">The preserved fixture label.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    public void EveryRelationshipMatchesStructuralReference(string label)
    {
        JsonElement fixture = FixtureFiles.Reference(label);
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(FixtureFiles.RequiredString(fixture, "file")));
        SummaryStatisticViews views = summary.Statistics.CreateViews();
        JsonElement definitions = FixtureFiles.ReadJson("reference/" + FixtureFiles.RequiredString(fixture, "sha256") + ".structure.json")
            .GetProperty("$roots")[1].GetProperty("value").GetProperty("m_definitionList");
        int edge = 0;
        for (int index = 0; index < definitions.GetArrayLength(); index++)
        {
            JsonElement containers = definitions[index].GetProperty("m_containers");
            SummaryStatisticDefinition definition = summary.Statistics.Definitions[index];
            Assert.AreEqual(containers.GetArrayLength(), definition.Containers.Count);
            for (int position = 0; position < containers.GetArrayLength(); position++)
            {
                JsonElement expected = containers[position];
                SummaryStatisticContainer container = definition.Containers[position];
                JsonElement handle = expected.GetProperty("m_handle");
                Assert.AreEqual(new StatisticKey(handle.GetProperty("m_nameSpace").GetInt64(), handle.GetProperty("m_id").GetInt64()), container.Key);
                Assert.AreEqual(new BigInteger(expected.GetProperty("m_orderHint").GetInt64()), container.OrderHint);
                Assert.AreEqual(position, container.Index);
                Assert.AreSame(definition, views.Relationships[edge].Definition);
                Assert.AreSame(container, views.Relationships[edge++].Container);
            }
        }

        Assert.AreEqual(edge, views.Relationships.Count);
    }

    /// <summary>Duplicate and cyclic relationships are edges, not recursive trees or overwritten dictionary entries.</summary>
    [TestMethod]
    public void RetainsDuplicateMissingAndCyclicRelationships()
    {
        byte[] definitions = Struct((0, Array(
            Definition(1, 0, Parent(2, 0)), Definition(1, 0), Definition(2, 2, Parent(1, 0)),
            Definition(3, 3, Parent(1, 8), Parent(1, 8), Parent(99, 0), Struct()),
            Definition(4, 3, Parent(1, null)), Definition(5, 3, Parent(1, -1)),
            Struct((3, Array(Parent(1, 0))), (4, Number(31))))));
        GameSummary summary = GameSummaryParser.Parse(Container([.. Struct(), .. definitions, .. Struct()]));
        SummaryStatisticViews views = summary.Statistics.CreateViews();
        Assert.AreEqual(9, views.Relationships.Count);
        Assert.AreEqual(3, views.Groups.Count);
        Assert.AreEqual(2, views.ScoreGroups.Count);
        SummaryStatisticGroup first = views.ScoreGroups[0];
        SummaryStatisticGroup duplicate = views.ScoreGroups[1];
        Assert.AreSame(first.Children, duplicate.Children);
        Assert.AreSame(first.OrderedChildren, duplicate.OrderedChildren);
        Assert.AreEqual(6, first.Children.Count);
        Assert.AreEqual(new BigInteger(5), first.OrderedChildren[0].Definition.Key?.Id);
        Assert.AreEqual(new BigInteger(4), first.OrderedChildren[^1].Definition.Key?.Id);
        Assert.AreEqual(2, views.Relationships[1].Parent?.Definitions.Count);
        Assert.IsNull(views.Relationships[4].Parent);
        Assert.IsNull(views.Relationships[5].Container.Key);
        Assert.IsNull(views.Relationships[5].Parent);
        Assert.IsNull(first.Children[^1].Definition.Key);
    }

    /// <summary>Repeated instances, namespace collisions, empty slots, bad pairs, ties and all raw events survive.</summary>
    [TestMethod]
    public void BuildSelectionAndOrderingPreserveSourceData()
    {
        byte[] definitions = Struct((0, Array(Definition(100, 5), Definition(101, 10),
            Definition(9, 4, Parent(100, 0), Parent(100, 1)), Definition(9, 4, Parent(100, 0)),
            Definition(10, 4), Definition(11, 3, Parent(101, 0)))));
        byte[] instances = Struct((0, Array(
            Instance(999, 9, Array(), Array(Event(14, 8191, (2 << 16) | 200), Event(15, 4096, 15), Event(16, 4096, 15),
                Event(0, -1, -1), Event(ulong.MaxValue, 0, (BigInteger)uint.MaxValue + 1), Struct())),
            Instance(42, 9, Array(Event(1, 1, 1))), Instance(999, 10, Array(Event(1, 1, 1))),
            Instance(999, 11, Array(Event(5, 2, null), Event(0, 1, null))))));
        byte[] repeated = Struct((0, Array(Instance(999, 9, Array(), Array(Event(17, 1, uint.MaxValue))))));
        GameSummary summary = GameSummaryParser.Parse(Container([.. Struct(), .. definitions, .. Struct(), .. instances, .. repeated]));
        SummaryStatisticViews views = summary.Statistics.CreateViews();
        SummaryBuildOrder build = views.BuildOrders.Single();
        Assert.AreEqual(1, build.Slot);
        Assert.AreEqual(7, build.Entries.Count);
        CollectionAssert.AreEqual(new BigInteger?[] { 15, 16, 14, 17, 0, ulong.MaxValue, null }, build.OrderedEntries.Select(entry => entry.Supply).ToArray());
        Assert.AreEqual(new BigInteger(1), build.Entries[0].WholeGameSeconds);
        Assert.AreEqual(new BigInteger(-1), build.Entries[3].WholeGameSeconds);
        Assert.AreEqual((ushort)200, build.Entries[0].SupplyCap);
        Assert.IsNull(build.Entries[3].SupplyCap);
        Assert.IsNull(build.Entries[4].SequenceNumber);
        Assert.IsNull(build.Entries[5].WholeGameSeconds);
        Assert.AreEqual(ushort.MaxValue, build.Entries[6].SequenceNumber);
        Assert.AreEqual(4, build.Entries[6].Instance.RootIndex);
        Assert.IsNull(build.Entries[0].Series.ResultPlayer);
        Assert.AreEqual(2, build.Entries[0].Statistic.Definitions.Count);
        Assert.AreSame(summary.Statistics.Instances[0].PlayerValues[1].Samples[0], build.Entries[0].Sample);
        SummaryStatistic graph = views.Graphs.Single();
        Assert.AreEqual(new BigInteger(11), graph.Key.Id);
        CollectionAssert.AreEqual(new BigInteger?[] { 2, 1 }, graph.Instances[0].PlayerValues[0].Samples.Select(sample => sample.Time).ToArray());
    }

    /// <summary>Unknown and unattached EVENT rows stay raw and are not guessed to be build-order entries.</summary>
    [TestMethod]
    public void NoTemplateDoesNotInventBuildOrders()
    {
        GameSummary summary = GameSummaryParser.Parse(StatisticsWireFixture.Create());
        Assert.IsEmpty(summary.Statistics.CreateViews().BuildOrders);
        Assert.IsNotEmpty(summary.Statistics.Instances);
        Assert.IsEmpty(GameSummaryParser.Parse(Minimal()).Statistics.CreateViews().Groups);
    }

    private static void AssertScore(SummaryStatistics statistics, SummaryStatisticViews views, JsonElement expected,
        Func<SummaryStatisticDefinition, string?> label)
    {
        foreach (JsonElement tab in expected.EnumerateArray())
        {
            SummaryStatisticGroup group = views.ScoreGroups.Single(group => group.Definition.Key == Key(tab.GetProperty("template")));
            Assert.AreEqual(tab.GetProperty("name").GetString(), label(group.Definition));
            foreach (JsonElement row in tab.GetProperty("rows").EnumerateArray())
            {
                StatisticKey key = Key(row.GetProperty("handle"));
                SummaryStatisticDefinition definition = group.Children.Single(child => child.Definition.Key == key).Definition;
                Assert.AreEqual(row.GetProperty("name").GetString(), label(definition));
                foreach (JsonProperty slot in row.GetProperty("final").EnumerateObject())
                {
                    SummaryStatisticSeries series = statistics.ByKey[key].Instances.Single().PlayerValues[int.Parse(slot.Name, CultureInfo.InvariantCulture)];
                    Assert.AreEqual(new BigInteger(slot.Value.GetInt64()), series.Samples[^1].Value);
                }
            }
        }
    }

    private static void AssertGraphs(SummaryStatisticViews views, JsonElement expected, Func<SummaryStatistic, string> label)
    {
        Assert.AreEqual(expected.EnumerateObject().Count(), views.Graphs.Count);
        foreach (SummaryStatistic graph in views.Graphs)
        {
            JsonElement slots = expected.GetProperty(label(graph));
            foreach (JsonProperty slot in slots.EnumerateObject())
            {
                SummaryStatisticSeries series = graph.Instances.Single().PlayerValues[int.Parse(slot.Name, CultureInfo.InvariantCulture)];
                Assert.AreEqual(slot.Value.GetArrayLength(), series.Samples.Count);
                for (int index = 0; index < series.Samples.Count; index++)
                {
                    Assert.AreEqual(new BigInteger(slot.Value[index][0].GetInt64()), series.Samples[index].Time);
                    Assert.AreEqual(new BigInteger(slot.Value[index][1].GetInt64()), series.Samples[index].Value);
                }
            }
        }
    }

    private static StatisticKey Key(JsonElement array) => new(array[0].GetInt64(), array[1].GetInt64());

    private static byte[] Handle(int space, int id) => Struct((0, Number(space)), (1, Number(id)));

    private static byte[] Definition(int id, int form, params byte[][] parents) => Struct((1, Handle(999, id)), (3, Array(parents)), (4, Number(form)));

    private static byte[] Parent(int id, int? order) => order is int number ? Struct((0, Handle(999, id)), (1, Number(number))) : Struct((0, Handle(999, id)));

    private static byte[] Instance(int space, int id, params byte[][] slots) => Struct((0, Handle(space, id)), (1, Array(slots)));

    private static byte[] Event(BigInteger value, BigInteger time, BigInteger? pair) => Struct((0, Number(value)),
        (1, pair.HasValue ? [4, 1, .. Number(pair.Value)] : [4, 0]), (2, Number(time)));
}

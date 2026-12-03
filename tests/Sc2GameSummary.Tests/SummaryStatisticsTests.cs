using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Checks complete statistic projection against independent references and edge-case wire fixtures.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class SummaryStatisticsTests
{
    /// <summary>Compares every real definition, instance, slot, and sample without using lossy semantic summaries.</summary>
    /// <param name="label">The preserved fixture label.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    public void MatchesEveryReferenceSample(string label)
    {
        JsonElement reference = FixtureFiles.Reference(label);
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file")));
        JsonElement roots = FixtureFiles.ReadJson("reference/" + FixtureFiles.RequiredString(reference, "sha256") + ".structure.json")
            .GetProperty("$roots");
        SummaryStatistics statistics = summary.Statistics;
        JsonElement definitions = roots[1].GetProperty("value").GetProperty("m_definitionList");
        Assert.AreEqual(643, statistics.Definitions.Count);
        Assert.AreEqual(definitions.GetArrayLength(), statistics.Definitions.Count);
        for (int index = 0; index < definitions.GetArrayLength(); index++)
        {
            JsonElement expected = definitions[index];
            SummaryStatisticDefinition actual = statistics.Definitions[index];
            StatisticKey key = Key(expected);
            Assert.AreEqual(index, actual.Index);
            Assert.AreEqual(key, actual.Key);
            Assert.AreSame(statistics.ByKey[key].Definitions.Single(), actual);
            Assert.IsNotNull(actual.NameBytes);
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(expected.GetProperty("m_name").GetString()!), actual.NameBytes.Value.ToArray());
            JsonElement form = expected.GetProperty("m_form");
            Assert.AreEqual(Number(form.GetProperty("value")), actual.Form?.Value);
            Assert.AreEqual(form.GetProperty("$enum").GetString(), actual.Form?.Name);
            Assert.AreEqual(Number(expected.GetProperty("m_flags")), actual.Flags);
            JsonElement tag = expected.GetProperty("m_uniqueTag");
            Assert.AreEqual(tag.ValueKind == JsonValueKind.Null ? null : tag.GetString(), actual.UniqueTag?.ToString());
            JsonElement text = expected.GetProperty("m_visual").GetProperty("m_text");
            if (text.ValueKind == JsonValueKind.Null)
            {
                Assert.IsNull(actual.TextReference);
            }
            else
            {
                Assert.AreEqual(Number(text.GetProperty("m_fileIndex")), actual.TextReference?.FileIndex);
                Assert.AreEqual(Number(text.GetProperty("m_id")), actual.TextReference?.Id);
            }
        }

        int instanceIndex = 0;
        int sampleCount = 0;
        for (int rootIndex = 3; rootIndex < roots.GetArrayLength(); rootIndex++)
        {
            JsonElement entries = roots[rootIndex].GetProperty("value").GetProperty("m_instanceList");
            for (int index = 0; index < entries.GetArrayLength(); index++)
            {
                JsonElement expected = entries[index];
                SummaryStatisticInstance actual = statistics.Instances[instanceIndex++];
                StatisticKey key = Key(expected);
                Assert.AreEqual(rootIndex, actual.RootIndex);
                Assert.AreEqual(index, actual.Index);
                Assert.AreEqual(key, actual.Key);
                Assert.AreSame(statistics.ByKey[key].Instances.Single(), actual);
                JsonElement slots = expected.GetProperty("m_values");
                Assert.AreEqual(slots.GetArrayLength(), actual.PlayerValues.Count);
                for (int slot = 0; slot < slots.GetArrayLength(); slot++)
                {
                    SummaryStatisticSeries series = actual.PlayerValues[slot];
                    Assert.AreEqual(slot, series.Slot);
                    Assert.AreSame(summary.ResultPlayers[slot], series.ResultPlayer);
                    Assert.AreEqual(slots[slot].GetArrayLength(), series.Samples.Count);
                    for (int sampleIndex = 0; sampleIndex < slots[slot].GetArrayLength(); sampleIndex++)
                    {
                        JsonElement sample = slots[slot][sampleIndex];
                        SummaryStatisticSample value = series.Samples[sampleIndex];
                        Assert.AreEqual(sampleIndex, value.Index);
                        Assert.AreEqual(Number(sample.GetProperty("m_value")), value.Value);
                        Assert.AreEqual(Number(sample.GetProperty("m_time")), value.Time);
                        JsonElement maximum = sample.GetProperty("m_maxValue");
                        Assert.AreEqual(maximum.ValueKind == JsonValueKind.Null ? (BigInteger?)null : Number(maximum), value.MaximumValue);
                        sampleCount++;
                    }
                }
            }
        }

        Assert.AreEqual(107, instanceIndex);
        Assert.AreEqual(instanceIndex, statistics.Instances.Count);
        Assert.AreEqual(1380, sampleCount);
        Assert.AreEqual(158, statistics.Definitions.Count(item => item.Key?.Namespace != 999));
        Assert.AreEqual(2, statistics.ByKey.Values.Count(item => item.Definitions.Count == 0));
        Assert.AreEqual(statistics.Definitions.Count, statistics.ByKey.Values.Sum(item => item.Definitions.Count));
        Assert.AreEqual(statistics.Instances.Count, statistics.ByKey.Values.Sum(item => item.Instances.Count));
    }

    /// <summary>Identical IDs across namespaces stay separate; repeated definitions/instances never overwrite each other.</summary>
    [TestMethod]
    public void MatchesCompleteKeysAndPreservesDuplicates()
    {
        SummaryStatistics statistics = GameSummaryParser.Parse(StatisticsWireFixture.Create()).Statistics;
        SummaryStatistic builtin = statistics.ByKey[new(999, 7)];
        SummaryStatistic custom = statistics.ByKey[new(42, 7)];
        Assert.AreEqual(new StatisticKey(999, 7), builtin.Key);
        Assert.AreEqual(2, builtin.Definitions.Count);
        Assert.AreEqual(2, builtin.Instances.Count);
        Assert.AreSame(statistics.Definitions[0], builtin.Definitions[0]);
        Assert.AreSame(statistics.Definitions[2], builtin.Definitions[1]);
        Assert.AreSame(statistics.Instances[0], builtin.Instances[0]);
        Assert.AreSame(statistics.Instances[4], builtin.Instances[1]);
        Assert.AreEqual(3, builtin.Instances[0].RootIndex);
        Assert.AreEqual(5, builtin.Instances[1].RootIndex);
        Assert.AreEqual(0, builtin.Instances[1].Index);
        Assert.HasCount(1, custom.Definitions);
        Assert.HasCount(1, custom.Instances);
        Assert.AreEqual("EVENT", custom.Definitions[0].Form?.Name);
        Assert.AreEqual(new BigInteger(31), builtin.Definitions[1].Form?.Value);
        Assert.IsNull(builtin.Definitions[1].Form?.Name);
        Assert.IsEmpty(statistics.ByKey[new(999, 8)].Instances);
        Assert.IsEmpty(statistics.ByKey[new(42, 99)].Definitions);
        Assert.AreEqual(BigInteger.Zero, statistics.ByKey[new(42, 99)].Instances[0].PlayerValues[0].Samples[0].Value);
        Assert.AreSame(statistics.Definitions[6], statistics.ByKey[new(0, 0)].Definitions.Single());
        Assert.AreSame(statistics.Definitions[7], statistics.ByKey[new(ulong.MaxValue, -1)].Definitions.Single());
        Assert.AreSame(statistics.Instances[7], statistics.ByKey[new(ulong.MaxValue, -1)].Instances.Single());
    }

    /// <summary>Empty slots and all sample positions survive without sorting, compacting, or selecting only final values.</summary>
    [TestMethod]
    public void PreservesSlotsAndAllRawSamples()
    {
        GameSummary summary = GameSummaryParser.Parse(StatisticsWireFixture.Create());
        SummaryStatisticInstance instance = summary.Statistics.Instances[0];
        Assert.HasCount(5, instance.PlayerValues);
        for (int slot = 0; slot < instance.PlayerValues.Count; slot++)
        {
            Assert.AreEqual(slot, instance.PlayerValues[slot].Slot);
        }

        Assert.IsEmpty(instance.PlayerValues[0].Samples);
        Assert.AreSame(summary.ResultPlayers[0], instance.PlayerValues[0].ResultPlayer);
        Assert.AreEqual("Empty", instance.PlayerValues[0].ResultPlayer?.ObjectType?.Name);
        Assert.AreEqual("Watcher", summary.Players[0].Role?.Name);
        Assert.AreEqual("Computer", instance.PlayerValues[1].ResultPlayer?.ObjectType?.Name);
        Assert.AreEqual(new BigInteger(2), instance.PlayerValues[1].ResultPlayer?.Scope?.Value);
        Assert.HasCount(5, instance.PlayerValues[1].Samples);
        IReadOnlyList<SummaryStatisticSample> samples = instance.PlayerValues[1].Samples;
        Assert.AreEqual(BigInteger.Zero, samples[0].Value);
        Assert.AreEqual(new BigInteger(-5), samples[1].Value);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), samples[1].MaximumValue);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), samples[2].Value);
        Assert.AreEqual(BigInteger.Zero, samples[2].MaximumValue);
        Assert.AreEqual(new BigInteger(10), samples[0].Time);
        Assert.AreEqual(samples[0].Time, samples[1].Time);
        Assert.AreEqual(new BigInteger(-7), samples[2].Time);
        Assert.IsNull(samples[3].Value);
        Assert.IsNull(samples[3].MaximumValue);
        Assert.IsNull(samples[3].Time);
        Assert.AreEqual(3, samples[3].Index);
        Assert.IsNotNull(samples[0].Raw.GetField("m_maxValue"));
        Assert.IsNull(samples[0].Raw.GetField("m_maxValue")!.Child);
        Assert.IsNull(samples[3].Raw.GetField("m_maxValue"));
        Assert.AreEqual(new BigInteger(42), samples[4].Raw.Fields!.Single(member => member.Tag == 90).Value.Number);
        Assert.IsEmpty(instance.PlayerValues[3].Samples);
        Assert.IsNull(instance.PlayerValues[4].ResultPlayer);
        Assert.AreEqual(new BigInteger(9), instance.PlayerValues[4].Samples[0].Value);
    }

    /// <summary>Partial handles remain unkeyed instead of being paired using invented zero components.</summary>
    [TestMethod]
    public void RetainsIncompleteHandlesAndMissingCollections()
    {
        SummaryStatistics statistics = GameSummaryParser.Parse(StatisticsWireFixture.Create()).Statistics;
        Assert.HasCount(8, statistics.Definitions);
        Assert.HasCount(9, statistics.Instances);
        Assert.HasCount(7, statistics.ByKey);
        Assert.IsNull(statistics.Definitions[4].Key);
        Assert.IsNull(statistics.Definitions[5].Key);
        Assert.IsNull(statistics.Instances[3].Key);
        Assert.IsNull(statistics.Instances[5].Key);
        Assert.IsFalse(statistics.ByKey.ContainsKey(new(42, 0)));
        Assert.AreEqual(new BigInteger(42), statistics.Definitions[4].Raw.GetField("m_handle")?.GetField("m_nameSpace")?.Number);
        Assert.AreEqual(new BigInteger(77), statistics.Instances[3].PlayerValues[0].Samples[0].Value);
        Assert.AreEqual(new BigInteger(88), statistics.Instances[5].PlayerValues[0].Samples[0].Value);
        Assert.IsEmpty(statistics.Instances[8].PlayerValues);
        Assert.IsNull(statistics.Instances[8].Raw.GetField("m_values"));
        SummaryStatistics empty = GameSummaryParser.Parse(SummaryWireFixture.Minimal()).Statistics;
        Assert.IsEmpty(empty.Definitions);
        Assert.IsEmpty(empty.Instances);
        Assert.IsEmpty(empty.ByKey);
    }

    /// <summary>Definition bytes and references stay raw, and stream parsing exposes the same statistics.</summary>
    [TestMethod]
    public void PreservesMetadataAndStreamResults()
    {
        using ChunkedReadStream stream = new(StatisticsWireFixture.Create(), 1);
        GameSummary summary = GameSummaryParser.Parse(stream);
        SummaryStatisticDefinition definition = summary.Statistics.Definitions[0];
        Assert.AreEqual("ff", Convert.ToHexStringLower(definition.NameBytes!.Value.Span));
        Assert.AreEqual(new FourCC(0x00ff4142), definition.UniqueTag);
        Assert.AreEqual(BigInteger.Zero, definition.Flags);
        Assert.AreEqual(new BigInteger(5), definition.TextReference?.FileIndex);
        Assert.AreEqual(new BigInteger(99), definition.TextReference?.Id);
        Assert.IsNull(summary.Statistics.Definitions[1].NameBytes);
        Assert.HasCount(9, summary.Statistics.Instances);
        Assert.IsFalse(stream.IsDisposed);
    }

    private static StatisticKey Key(JsonElement value)
    {
        JsonElement handle = value.GetProperty("m_handle");
        return new(Number(handle.GetProperty("m_nameSpace")), Number(handle.GetProperty("m_id")));
    }

    private static BigInteger Number(JsonElement value) => BigInteger.Parse(value.GetRawText(), CultureInfo.InvariantCulture);
}

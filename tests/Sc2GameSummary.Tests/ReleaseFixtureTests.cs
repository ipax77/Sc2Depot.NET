using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2GameSummary.Bsn;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Checks real historical observer roles and uncompacted participant slots for the preview release.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class ReleaseFixtureTests
{
    /// <summary>Checks the full historical tree, all root spans, input hash, and exact consumption.</summary>
    [TestMethod]
    public void HistoricalStructureMatchesReference()
    {
        JsonElement manifest = FixtureFiles.ReadJson("release-readiness/manifest.json");
        byte[] bytes = ReadSummary();
        Assert.AreEqual(8761, bytes.Length);
        Assert.AreEqual(manifest.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        S2gsStructure structure = S2gsStructuralReader.Read(bytes);
        JsonElement expected = FixtureFiles.ReadJson("release-readiness/expected.json");
        JsonElement roots = FixtureFiles.ReadJson("release-readiness/structure.json").GetProperty("$roots");
        Assert.AreEqual(9, structure.Roots.Length);
        Assert.AreEqual(42089, structure.ConsumedBytes);
        Assert.AreEqual(structure.Payload.Length, structure.ConsumedBytes);
        Assert.AreEqual(expected.GetProperty("inflatedSha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(structure.Payload.Span)));
        for (int index = 0; index < structure.Roots.Length; index++)
        {
            JsonElement span = expected.GetProperty("roots")[index];
            Assert.AreEqual(span.GetProperty("offset").GetInt32(), structure.Roots[index].Offset);
            Assert.AreEqual(span.GetProperty("end").GetInt32(), structure.Roots[index].End);
            BsnReferenceAssert.Matches(roots[index].GetProperty("value"), structure.Roots[index], structure.Payload, $"release.roots[{index}]");
        }
    }

    /// <summary>Real Null-choice observers, participant outcomes, and every build sample retain original slots.</summary>
    /// <param name="streamInput">Whether to exercise the stream API.</param>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ObserversAndBuildSlotsRemainUnchanged(bool streamInput)
    {
        byte[] bytes = ReadSummary();
        using MemoryStream stream = new(bytes);
        GameSummary summary = streamInput ? GameSummaryParser.Parse(stream) : GameSummaryParser.Parse(bytes);
        Assert.IsTrue(stream.CanRead);
        Assert.AreEqual(16, summary.Players.Count);
        Assert.AreEqual(16, summary.ResultPlayers.Count);
        int[] watchers = [2, 8, 9, 12, 13, 14];
        CollectionAssert.AreEqual(watchers, summary.Players.Where(player => player.Role?.Name == "Watcher").Select(player => player.Slot).ToArray());
        foreach (int slot in watchers)
        {
            SummaryPlayer player = summary.Players[slot];
            Assert.IsNull(player.Result);
            SummaryValue? child = player.Raw.GetField("m_role")?.Child;
            Assert.IsNotNull(child);
            Assert.AreEqual("Null", child.TypeKind);
            Assert.AreEqual(0, child.WireBytes.Length);
        }

        Assert.AreEqual("LOSS", summary.Players[10].Result?.Name);
        Assert.AreEqual("WIN", summary.Players[11].Result?.Name);
        Assert.IsTrue(summary.Map!.Raw.Fields!.Any(field => field.Tag == 2 && field.Name is null));
        SummaryStatisticViews views = summary.Statistics.CreateViews();
        int[] participantSlots = [10, 11];
        CollectionAssert.AreEqual(participantSlots, views.BuildOrders.Select(build => build.Slot).ToArray());
        JsonElement expected = FixtureFiles.ReadJson("release-readiness/expected.json").GetProperty("build");
        foreach (SummaryBuildOrder build in views.BuildOrders)
        {
            JsonElement events = expected.GetProperty(build.Slot == 10 ? "10" : "11");
            Assert.AreEqual(64, build.Entries.Count);
            Assert.AreEqual(64, events.GetArrayLength());
            for (int index = 0; index < events.GetArrayLength(); index++)
            {
                SummaryBuildOrderEntry entry = build.OrderedEntries[index];
                JsonElement reference = events[index];
                Assert.AreEqual(new StatisticKey(reference.GetProperty("handle")[0].GetInt64(), reference.GetProperty("handle")[1].GetInt64()), entry.Statistic.Key);
                Assert.AreEqual(new BigInteger(reference.GetProperty("supply").GetInt64()), entry.Supply);
                Assert.AreEqual(new BigInteger(reference.GetProperty("time").GetInt64()), entry.Sample.Time);
                Assert.AreEqual(new BigInteger(reference.GetProperty("clock").GetInt64()), entry.WholeGameSeconds);
                Assert.AreEqual((ushort)reference.GetProperty("cap").GetInt32(), entry.SupplyCap);
                Assert.AreEqual((ushort)reference.GetProperty("order").GetInt32(), entry.SequenceNumber);
                Assert.AreEqual(new BigInteger(reference.GetProperty("maximum").GetInt64()), entry.Sample.MaximumValue);
                Assert.AreEqual(reference.GetProperty("rootIndex").GetInt32(), entry.Instance.RootIndex);
                Assert.AreEqual(reference.GetProperty("instanceIndex").GetInt32(), entry.Instance.Index);
                Assert.AreEqual(reference.GetProperty("sampleIndex").GetInt32(), entry.Sample.Index);
                Assert.AreSame(summary.ResultPlayers[build.Slot], entry.Series.ResultPlayer);
            }
        }
    }

    private static byte[] ReadSummary() => FixtureFiles.ReadBytes("release-readiness/" +
        FixtureFiles.ReadJson("release-readiness/manifest.json").GetProperty("file").GetString());
}

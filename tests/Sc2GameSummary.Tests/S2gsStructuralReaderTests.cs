using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Sc2GameSummary.Bsn;
using Sc2GameSummary.Containers;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Checks complete decoded trees against independently preserved structural evidence.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class S2gsStructuralReaderTests
{
    /// <summary>Compares every serialized value, root type/span, and consumed byte count.</summary>
    /// <param name="label">The preserved fixture label.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    public void MatchesCompleteReference(string label)
    {
        JsonElement reference = FixtureFiles.Reference(label);
        byte[] container = FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file"));
        S2gsStructure result = S2gsStructuralReader.Read(container);
        JsonElement expected = FixtureFiles.ReadJson("reference/" + FixtureFiles.RequiredString(reference, "sha256") + ".structure.json")
            .GetProperty("$roots");
        JsonElement spans = reference.GetProperty("roots");
        Assert.AreEqual(expected.GetArrayLength(), result.Roots.Length);
        Assert.AreEqual(spans.GetArrayLength(), result.Roots.Length);
        Assert.AreEqual(15, result.Roots.Length);
        Assert.AreEqual(reference.GetProperty("consumedBytes").GetInt32(), result.ConsumedBytes);
        Assert.AreEqual(reference.GetProperty("inflatedBytes").GetInt32(), result.Payload.Length);
        Assert.AreEqual(result.Payload.Length, result.ConsumedBytes);
        int position = 0;
        for (int index = 0; index < result.Roots.Length; index++)
        {
            BsnNode root = result.Roots[index];
            Assert.AreEqual(position, root.Offset);
            Assert.AreEqual(spans[index].GetProperty("offset").GetInt32(), root.Offset);
            Assert.AreEqual(spans[index].GetProperty("end").GetInt32(), root.End);
            Assert.AreEqual(spans[index].GetProperty("type").GetString(), root.Type?.Name);
            Assert.AreEqual(expected[index].GetProperty("$type").GetString(), root.Type?.Name);
            BsnReferenceAssert.Matches(expected[index].GetProperty("value"), root, result.Payload, $"{label}.roots[{index}]");
            position = root.End;
        }
    }

    /// <summary>The three leading roots are mandatory; instance-list count is not fixed at twelve.</summary>
    /// <param name="rootCount">The number of empty struct roots.</param>
    [TestMethod]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(16)]
    public void AcceptsVariableInstanceCounts(int rootCount)
    {
        byte[] payload = EmptyRoots(rootCount);
        S2gsStructure result = S2gsStructuralReader.ReadPayload(payload);
        Assert.AreEqual(rootCount, result.Roots.Length);
        Assert.AreEqual(payload.Length, result.ConsumedBytes);
        Assert.AreEqual("Battlenet::S2Game::Summary::Data", result.Roots[0].Type?.Name);
        Assert.AreEqual("Battlenet::Result::DefinitionListContainer", result.Roots[1].Type?.Name);
        Assert.AreEqual("Battlenet::Result::PlayerListContainer", result.Roots[2].Type?.Name);
        foreach (BsnNode root in result.Roots.Skip(3))
        {
            Assert.AreEqual("Battlenet::Result::InstanceListContainer", root.Type?.Name);
        }
    }

    /// <summary>Rejects missing mandatory roots, incomplete final roots, and invalid trailing bytes.</summary>
    /// <param name="hex">The malformed payload.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("0500")]
    [DataRow("05000500")]
    [DataRow("0500050005")]
    [DataRow("05000500050005")]
    [DataRow("050005000500ff")]
    [DataRow("0500050005000900")]
    public void RejectsIncompleteOrInvalidSequences(string hex) =>
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.ReadPayload(Convert.FromHexString(hex)));

    /// <summary>A root prefix is not a successful parse when its last value is truncated.</summary>
    [TestMethod]
    public void RejectsTruncationInsideEveryRealRoot()
    {
        JsonElement reference = FixtureFiles.Reference("eu-talv-example");
        byte[] payload = ZpmcContainerReader.Read(FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file")));
        foreach (JsonElement root in reference.GetProperty("roots").EnumerateArray())
        {
            int end = root.GetProperty("end").GetInt32();
            Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.ReadPayload(payload.AsMemory(0, end - 1)));
        }
    }

    /// <summary>Node limits apply cumulatively, including absent fields, across root boundaries.</summary>
    [TestMethod]
    public void SharesNodeBudgetAcrossRoots()
    {
        byte[] payload = EmptyRoots(4);
        S2gsStructure result = S2gsStructuralReader.ReadPayload(payload);
        int nodes = result.Roots.Sum(root => 1 + ((BsnStructValue)root.Value!).MissingFields.Length);
        Assert.AreEqual(4, S2gsStructuralReader.ReadPayload(payload, new() { MaxNodes = nodes }).Roots.Length);
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.ReadPayload(payload, new() { MaxNodes = nodes - 1 }));
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.ReadPayload(payload, new() { MaxInputBytes = payload.Length - 1 }));
    }

    /// <summary>Container inflation uses the decoder's input limit before allocating a payload.</summary>
    [TestMethod]
    public void AppliesLimitsBeforeInflation()
    {
        JsonElement reference = FixtureFiles.Reference("eu-talv-example");
        byte[] container = FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file"));
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.Read(container, new() { MaxInputBytes = 1 }));
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.Read(container, maxContainerBytes: container.Length - 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => S2gsStructuralReader.Read(container, new() { MaxNodes = 0 }));
    }

    /// <summary>Optional schema bounds are forwarded to the sequence's shared decoder.</summary>
    [TestMethod]
    public void SeparatesSchemaBoundsFromResourceLimits()
    {
        // Summary field 7 (m_simulationTime, s32) holds an out-of-bounds uint64.
        byte[] payload = Convert.FromHexString("05020e09feffffffffffffffff0305000500");
        Assert.AreEqual(payload.Length, S2gsStructuralReader.ReadPayload(payload).ConsumedBytes);
        Assert.ThrowsExactly<InvalidDataException>(() => S2gsStructuralReader.ReadPayload(payload, strictSchemaBounds: true));
        Assert.AreEqual(3, S2gsStructuralReader.ReadPayload(EmptyRoots(3), strictSchemaBounds: true).Roots.Length);
    }

    private static byte[] EmptyRoots(int count) => Enumerable.Range(0, count).SelectMany(_ => new byte[] { 5, 0 }).ToArray();
}

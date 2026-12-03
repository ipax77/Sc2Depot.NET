using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Validates public typed views without compacting slots or normalizing raw values.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class GameSummaryTests
{
    /// <summary>Matches typed fields against each preserved structural reference.</summary>
    /// <param name="label">The fixture label.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    public void MatchesTypedFixtureValues(string label)
    {
        JsonElement reference = FixtureFiles.Reference(label);
        byte[] bytes = FixtureFiles.ReadBytes(FixtureFiles.RequiredString(reference, "file"));
        GameSummary summary = GameSummaryParser.Parse(bytes);
        JsonElement roots = FixtureFiles.ReadJson("reference/" + FixtureFiles.RequiredString(reference, "sha256") + ".structure.json")
            .GetProperty("$roots");
        JsonElement data = roots[0].GetProperty("value");
        Assert.AreEqual(reference.GetProperty("consumedBytes").GetInt32(), summary.ConsumedBytes);
        Assert.AreEqual(roots.GetArrayLength(), summary.Roots.Count);
        Assert.AreEqual(Number(data.GetProperty("m_simulationTime")), summary.SimulationTime);
        Assert.AreEqual(Number(data.GetProperty("m_endTime")), summary.EndTime);
        JsonElement instance = data.GetProperty("m_instanceHandle");
        Assert.IsNotNull(summary.Instance);
        Assert.AreEqual(Number(instance.GetProperty("m_instanceId")), summary.Instance.InstanceId);
        Assert.AreEqual(Number(instance.GetProperty("m_serverLabel")), summary.Instance.ServerLabel);
        Assert.AreEqual(Number(instance.GetProperty("m_serverEpoch")), summary.Instance.ServerEpoch);
        JsonElement map = data.GetProperty("m_mapLink");
        Assert.IsNotNull(summary.Map);
        Assert.AreEqual(Number(map.GetProperty("m_variantIndex")), summary.Map.VariantIndex);
        Assert.AreEqual(map.GetProperty("m_speed").GetString(), summary.Map.Speed?.ToString());
        JsonElement entries = map.GetProperty("m_extraEntries");
        Assert.AreEqual(entries.GetArrayLength(), summary.Map.Entries.Count);
        for (int index = 0; index < entries.GetArrayLength(); index++)
        {
            SummaryMapEntry entry = summary.Map.Entries[index];
            Assert.AreEqual(Number(entries[index].GetProperty("m_handle").GetProperty("m_id")), entry.Id);
            Assert.AreEqual(Number(entries[index].GetProperty("m_handle").GetProperty("m_version")), entry.Version);
            AssertEnum(entries[index].GetProperty("m_type"), entry.Type);
        }

        JsonElement name = data.GetProperty("m_workingSet").GetProperty("m_name");
        Assert.IsNotNull(summary.MapNameReference);
        Assert.AreEqual(Number(name.GetProperty("m_fileIndex")), summary.MapNameReference.FileIndex);
        Assert.AreEqual(Number(name.GetProperty("m_id")), summary.MapNameReference.Id);
        JsonElement players = data.GetProperty("m_playerList");
        Assert.AreEqual(16, summary.Players.Count);
        Assert.AreEqual(players.GetArrayLength(), summary.Players.Count);
        for (int slot = 0; slot < players.GetArrayLength(); slot++)
        {
            SummaryPlayer player = summary.Players[slot];
            Assert.AreEqual(slot, player.Slot);
            AssertObject(players[slot].GetProperty("m_playerObject"), player.PlayerObject);
            JsonProperty role = players[slot].GetProperty("m_role").EnumerateObject().Single();
            Assert.AreEqual(role.Name, player.Role?.Name);
            AssertEnum(role.Value.GetProperty("m_resultCode"), player.Result);
            JsonElement race = players[slot].GetProperty("m_actualRace");
            Assert.AreEqual(race.ValueKind == JsonValueKind.Null ? null : race.GetString(), player.ActualRace?.ToString());
        }

        JsonElement resultPlayers = roots[2].GetProperty("value").GetProperty("m_playerList");
        Assert.AreEqual(resultPlayers.GetArrayLength(), summary.ResultPlayers.Count);
        for (int index = 0; index < resultPlayers.GetArrayLength(); index++)
        {
            AssertObject(resultPlayers[index], summary.ResultPlayers[index]);
        }

        using MemoryStream stream = new(bytes);
        GameSummary fromStream = GameSummaryParser.Parse(stream);
        Assert.AreEqual(summary.ConsumedBytes, fromStream.ConsumedBytes);
        for (int index = 0; index < summary.Roots.Count; index++)
        {
            Assert.IsTrue(summary.Roots[index].WireBytes.Span.SequenceEqual(fromStream.Roots[index].WireBytes.Span));
        }
    }

    /// <summary>Empty/computer/observer/unknown slots survive before later players; scopes do not renumber them.</summary>
    [TestMethod]
    public void PreservesSlotsVariantsAndRawClocks()
    {
        GameSummary summary = GameSummaryParser.Parse(SummaryWireFixture.Container(SummaryWireFixture.Payload()));
        Assert.AreEqual(6, summary.Players.Count);
        CollectionAssert.AreEqual(Enumerable.Range(0, 6).ToArray(), summary.Players.Select(player => player.Slot).ToArray());
        Assert.AreEqual("Empty", summary.Players[0].PlayerObject?.ObjectType?.Name);
        Assert.AreEqual(false, summary.Players[0].PlayerObject?.Flag);
        Assert.AreEqual(new BigInteger(9), summary.Players[0].PlayerObject?.Scope?.Value);
        Assert.AreEqual("Computer", summary.Players[1].PlayerObject?.ObjectType?.Name);
        Assert.AreEqual(true, summary.Players[1].PlayerObject?.Flag);
        Assert.IsNull(summary.Players[1].PlayerObject?.Toon);
        Assert.AreEqual("LOSS", summary.Players[1].Result?.Name);
        Assert.AreEqual("Watcher", summary.Players[2].Role?.Name);
        Assert.IsNull(summary.Players[2].Result);
        Assert.AreEqual("Prot", summary.Players[2].ActualRace?.ToString());
        SummaryValue watcher = summary.Players[2].Raw.GetField("m_role")!.Child!;
        Assert.AreEqual(-1, watcher.WireTag);
        Assert.AreEqual(watcher.Offset, watcher.End);
        Assert.AreEqual(new BigInteger(17), summary.Players[3].PlayerObject?.ObjectType?.Tag);
        Assert.IsNull(summary.Players[3].PlayerObject?.ObjectType?.Name);
        Assert.AreEqual(new BigInteger(77), summary.Players[3].PlayerObject?.Scope?.Value);
        Assert.IsNull(summary.Players[3].PlayerObject?.Scope?.Name);
        Assert.AreEqual(new BigInteger(12), summary.Players[3].Role?.Tag);
        Assert.IsNull(summary.Players[3].Role?.Name);
        Assert.AreEqual(new BigInteger(29), summary.Players[4].Result?.Value);
        Assert.IsNull(summary.Players[4].Result?.Name);
        Assert.AreEqual("AB\0ÿ", summary.Players[4].ActualRace?.ToString());
        Assert.AreEqual(new BigInteger(ulong.MaxValue), summary.Players[4].PlayerObject?.Toon?.Id);
        Assert.AreEqual("\0\0S2", summary.Players[4].PlayerObject?.Toon?.ProgramId?.ToString());
        Assert.IsNull(summary.Players[5].PlayerObject);
        Assert.IsNull(summary.Players[5].Role);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), summary.SimulationTime);
        Assert.AreEqual(new BigInteger(-123456789012345), summary.EndTime);
        Assert.AreEqual(new BigInteger(-9876543210), summary.Instance?.ServerEpoch);
        Assert.AreEqual(new BigInteger(999), summary.Map?.VariantIndex);
        Assert.AreEqual(new BigInteger(14), summary.Map?.Entries[0].Type?.Value);
        Assert.IsNull(summary.Map?.Entries[0].Type?.Name);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), summary.Map?.Entries[0].Id);
        Assert.AreEqual(new BigInteger(-7), summary.Map?.Entries[0].Version);
        Assert.AreEqual(3, summary.ResultPlayers.Count);
        Assert.AreEqual("Player", summary.ResultPlayers[0].ObjectType?.Name);
        Assert.AreEqual("Empty", summary.ResultPlayers[1].ObjectType?.Name);
        Assert.AreEqual("Computer", summary.ResultPlayers[2].ObjectType?.Name);
    }

    /// <summary>All raw roots and unknown payloads remain accessible through the public API.</summary>
    [TestMethod]
    public void PreservesUnknownFieldsAndExactBytes()
    {
        byte[] payload = SummaryWireFixture.Payload();
        byte[] container = SummaryWireFixture.Container(payload);
        GameSummary summary = GameSummaryParser.Parse(container);
        System.Array.Fill(container, (byte)0);
        CollectionAssert.AreEqual(payload, summary.Roots.SelectMany(root => root.WireBytes.ToArray()).ToArray());
        SummaryField unknown = summary.Roots[0].Fields!.Single(member => member.Tag == 90);
        Assert.IsNull(unknown.Name);
        Assert.IsNull(unknown.Value.TypeName);
        Assert.IsNull(unknown.Value.TypeKind);
        IReadOnlyList<SummaryField> fields = unknown.Value.Fields!;
        Assert.AreEqual(new BigInteger(-42), fields[0].Value.Number);
        Assert.AreEqual("ff01020304050607", Convert.ToHexStringLower(fields[1].Value.Bytes!.Value.Span));
        Assert.AreEqual(9, fields[2].Value.BitCount);
        Assert.AreEqual("81ff", Convert.ToHexStringLower(fields[2].Value.Bytes!.Value.Span));
        Assert.AreEqual((byte)255, fields[3].Value.Items![0].Byte);
        Assert.IsNull(fields[3].Value.Items![0].Boolean);
        Assert.AreEqual(4, fields[4].Value.WireTag);
        Assert.IsNull(fields[4].Value.Child);
        SummaryValue choice = summary.Players[3].PlayerObject!.Raw.GetField("m_playerObjectType")!;
        Assert.AreEqual(new BigInteger(ulong.MaxValue), choice.Child!.Fields![0].Value.Number);
        Assert.AreEqual("ff00", Convert.ToHexStringLower(summary.Players[3].Raw.GetField("m_role")!.Child!.Bytes!.Value.Span));
    }

    /// <summary>Missing fields, explicit optional absence, and zero/false remain distinct without applying defaults.</summary>
    [TestMethod]
    public void PreservesAbsenceWithoutInventingDefaults()
    {
        GameSummary minimal = GameSummaryParser.Parse(SummaryWireFixture.Minimal());
        Assert.IsNull(minimal.Map);
        Assert.IsNull(minimal.MapNameReference);
        Assert.IsNull(minimal.Instance);
        Assert.IsNull(minimal.SimulationTime);
        Assert.IsNull(minimal.EndTime);
        Assert.IsEmpty(minimal.Players);
        Assert.IsEmpty(minimal.ResultPlayers);
        Assert.Contains("m_playerList", minimal.Roots[0].MissingFields);
        Assert.IsNull(minimal.Roots[0].GetField("m_playerList"));
        GameSummary summary = GameSummaryParser.Parse(SummaryWireFixture.Container(SummaryWireFixture.Payload()));
        SummaryValue optional = summary.Players[0].Raw.GetField("m_actualRace")!;
        Assert.AreEqual(4, optional.WireTag);
        Assert.IsNull(optional.Child);
        Assert.IsNull(summary.Players[5].Raw.GetField("m_actualRace"));
        Assert.AreEqual(false, summary.Players[0].PlayerObject?.Flag);
    }

    /// <summary>The public strictness setting preserves the default lenient policy while enforcing requested bounds.</summary>
    [TestMethod]
    public void HonorsOptionalSchemaBounds()
    {
        byte[] container = SummaryWireFixture.Container(SummaryWireFixture.Payload());
        Assert.IsNotNull(GameSummaryParser.Parse(container));
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(container, new() { StrictSchemaBounds = true }));
        Assert.AreEqual(3, GameSummaryParser.Parse(SummaryWireFixture.Minimal(), new() { StrictSchemaBounds = true }).Roots.Count);
    }

    private static void AssertObject(JsonElement expected, SummaryPlayerObject? actual)
    {
        Assert.IsNotNull(actual);
        AssertEnum(expected.GetProperty("m_scope"), actual.Scope);
        JsonProperty kind = expected.GetProperty("m_playerObjectType").EnumerateObject().Single();
        Assert.AreEqual(kind.Name, actual.ObjectType?.Name);
        if (kind.Name == "Player")
        {
            JsonElement toon = kind.Value.GetProperty("m_toonHandle");
            Assert.IsNotNull(actual.Toon);
            Assert.AreEqual(Number(toon.GetProperty("m_region")), actual.Toon.Region);
            Assert.AreEqual(Number(toon.GetProperty("m_realm")), actual.Toon.Realm);
            Assert.AreEqual(Number(toon.GetProperty("m_id")), actual.Toon.Id);
            Assert.AreEqual(toon.GetProperty("m_programId").GetString(), actual.Toon.ProgramId?.ToString());
        }
        else
        {
            Assert.IsNull(actual.Toon);
            Assert.AreEqual(kind.Value.GetBoolean(), actual.Flag);
        }
    }

    private static void AssertEnum(JsonElement expected, SummaryEnumValue? actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(Number(expected.GetProperty("value")), actual.Value);
        Assert.AreEqual(expected.GetProperty("$enum").GetString(), actual.Name);
    }

    private static BigInteger Number(JsonElement value) => BigInteger.Parse(value.GetRawText(), CultureInfo.InvariantCulture);
}

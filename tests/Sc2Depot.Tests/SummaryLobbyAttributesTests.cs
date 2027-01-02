using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Checks lobby tables, working-set choices, and player scopes against preserved and synthetic data.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class SummaryLobbyAttributesTests
{
    /// <summary>Checks every definition, code and selection against independent structural JSON.</summary>
    /// <param name="label">The Direct Strike fixture label or historical fixture directory.</param>
    [TestMethod]
    [DataRow("eu-talv-example")]
    [DataRow("us-commanders")]
    [DataRow("eu-commanders")]
    [DataRow("eu-pax-11256")]
    [DataRow("eu-pax-11257")]
    [DataRow("build-order")]
    [DataRow("release-readiness")]
    public void MatchesReference(string label)
    {
        bool historical = label is "build-order" or "release-readiness";
        JsonElement manifest = historical ? FixtureFiles.ReadJson(label + "/manifest.json") : FixtureFiles.Reference(label);
        string file = (historical ? label + "/" : "") + FixtureFiles.RequiredString(manifest, "file");
        string structure = historical ? label + "/structure.json"
            : "reference/" + FixtureFiles.RequiredString(manifest, "sha256") + ".structure.json";
        JsonElement data = FixtureFiles.ReadJson(structure).GetProperty("$roots")[0].GetProperty("value");
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(file));
        SummaryLobbyAttributes lobby = summary.LobbyAttributes;
        Assert.AreSame(lobby, summary.LobbyAttributes);
        JsonElement definitions = data.GetProperty("m_definitionList");
        Assert.HasCount(definitions.GetArrayLength(), lobby.Definitions);
        Dictionary<LobbyAttributeKey, JsonElement> tables = [];
        for (int i = 0; i < lobby.Definitions.Count; i++)
        {
            JsonElement expected = definitions[i];
            LobbyAttributeDefinition definition = lobby.Definitions[i];
            LobbyAttributeKey key = Key(expected.GetProperty("m_handle"));
            Assert.AreEqual(i, definition.Index);
            Assert.AreEqual(key, definition.Key);
            AssertText(expected, definition.TextReference);
            JsonElement table = expected.GetProperty("m_table");
            tables.Add(key, table);
            Assert.HasCount(table.GetArrayLength(), definition.Entries);
            for (int j = 0; j < definition.Entries.Count; j++)
            {
                LobbyAttributeEntry entry = definition.Entries[j];
                Assert.AreEqual(j, entry.Index);
                Assert.AreEqual(table[j].GetProperty("m_code").GetString(), entry.Code?.ToString());
                AssertText(table[j], entry.TextReference);
            }
        }

        JsonElement instances = data.GetProperty("m_workingSet").GetProperty("m_instances");
        Assert.HasCount(instances.GetArrayLength(), lobby.Instances);
        for (int i = 0; i < lobby.Instances.Count; i++)
        {
            LobbyAttributeInstance instance = lobby.Instances[i];
            LobbyAttributeKey key = Key(instances[i].GetProperty("m_definitionHandle"));
            Assert.AreEqual(i, instance.Index);
            Assert.AreEqual(key, instance.Key);
            Assert.AreSame(instance, lobby.FindInstance(key));
            Assert.AreEqual(key, instance.Definition?.Key);
            JsonProperty choice = instances[i].GetProperty("m_data").EnumerateObject().Single();
            Assert.AreEqual(choice.Name, instance.Variant?.Name);
            bool slot = choice.Name == "slot";
            Assert.HasCount(slot ? choice.Value.GetArrayLength() : 1, instance.Selections);
            for (int j = 0; j < instance.Selections.Count; j++)
            {
                JsonElement expected = slot ? choice.Value[j] : choice.Value;
                LobbyAttributeSelection actual = instance.Selections[j];
                int index = expected.GetProperty("m_index").GetInt32();
                Assert.AreEqual(slot ? j : (int?)null, actual.Scope);
                Assert.AreEqual(new BigInteger(index), actual.Index);
                Assert.AreEqual(expected.GetProperty("m_baked").GetBoolean(), actual.Baked);
                Assert.AreSame(instance.Definition!.Entries[index], actual.Entry);
                Assert.AreEqual(tables[key][index].GetProperty("m_code").GetString(), actual.Code?.ToString());
            }
        }
    }

    /// <summary>The caller can resolve definition and option labels using the existing S2ML API.</summary>
    [TestMethod]
    public void ResolvesReferencesThroughCallerTable()
    {
        string hash = FixtureFiles.RequiredString(FixtureFiles.ReadJson("localization/manifest.json"), "sourceSummary");
        GameSummary summary = GameSummaryParser.Parse(FixtureFiles.ReadBytes(hash + ".s2gs"));
        LobbyAttributeInstance? attribute = summary.LobbyAttributes.FindInstance(new(172033, 3));
        Assert.IsNotNull(attribute);
        LobbyAttributeSelection? selection = attribute.ForPlayer(summary.Players[0]);
        Assert.IsNotNull(selection);
        Assert.AreEqual("0005", selection.Code?.ToString());
        Assert.AreEqual("Commander", Resolve(attribute.Definition!.TextReference!));
        Assert.AreEqual("Select", Resolve(selection.Entry!.TextReference!));

        string? Resolve(SummaryStringReference text) =>
            summary.Localization.Resolve(text, [new FourCC(0x656e5553)], file =>
            {
                using MemoryStream xml = new(FixtureFiles.ReadBytes("localization/" + file.Sha256 + ".s2ml"));
                return S2mlStringTable.Parse(xml);
            }).Text;
    }

    /// <summary>Player list positions, special scopes and game data never substitute for a slot choice.</summary>
    [TestMethod]
    public void UsesOriginalScopeAndLocalTable()
    {
        byte[] players = Array(Player(1), Player(0), Player(20), Player(-1), Player(ulong.MaxValue), Struct(), Player(3));
        byte[] a = Handle(0, 7);
        byte[] b = Handle(ulong.MaxValue, 7);
        GameSummary summary = Parse(players, Array(Definition(a, 65), Definition(b, 66)),
            Array(Instance(b, Slots(Index(0), Index(1))), Instance(a, Game(Index(0)))));
        LobbyAttributeInstance slots = summary.LobbyAttributes.Instances[0];
        Assert.AreEqual(new LobbyAttributeKey(ulong.MaxValue, 7), slots.Key);
        Assert.AreSame(slots.Selections[1], slots.ForPlayer(summary.Players[0]));
        Assert.AreEqual(new FourCC(0x00ff4200), slots.ForPlayer(summary.Players[1])?.Code);
        Assert.IsNull(slots.ForPlayer(summary.Players[0])?.Entry);
        foreach (SummaryPlayer player in summary.Players.Skip(2))
        {
            Assert.IsNull(slots.ForPlayer(player));
        }

        LobbyAttributeInstance game = summary.LobbyAttributes.Instances[1];
        Assert.IsNull(game.ForPlayer(summary.Players[1]));
        Assert.IsNull(game.Selections.Single().Scope);
        Assert.AreEqual(new FourCC(0x00ff4100), game.Selections.Single().Code);
        Assert.ThrowsExactly<ArgumentNullException>(() => slots.ForPlayer(null!));
    }

    /// <summary>Lenient parsing preserves extra entries without treating special scopes as player slots.</summary>
    [TestMethod]
    public void LimitsPlayerLookupToSlotScopes()
    {
        byte[] key = Handle(0, 1);
        byte[] slots = Slots(Enumerable.Repeat(Index(0), 21).ToArray());
        GameSummary summary = Parse(Array(Player(15), Player(16), Player(20)), Array(Definition(key, 65)),
            Array(Instance(key, slots)));
        LobbyAttributeInstance instance = summary.LobbyAttributes.Instances.Single();
        Assert.HasCount(21, instance.Selections);
        Assert.AreSame(instance.Selections[15], instance.ForPlayer(summary.Players[0]));
        Assert.IsNull(instance.ForPlayer(summary.Players[1]));
        Assert.IsNull(instance.ForPlayer(summary.Players[2]));
    }

    /// <summary>Repeated handles, incomplete keys and missing tables retain evidence without guessing.</summary>
    [TestMethod]
    public void PreservesAmbiguityAndUnknownVariants()
    {
        byte[] a = Handle(1, 2);
        byte[] b = Handle(3, 2);
        byte[] partial = Struct((1, Number(2)));
        SummaryLobbyAttributes lobby = Parse(Array(), Array(Definition(a, 65), Definition(a, 66),
            Definition(partial, 67), Definition(b, 68)), Array(
                Instance(a, Game(Index(0))), Instance(partial, Game(Index(0))), Instance(Handle(9, 2), Game(Index(0))),
                Instance(b, Game(Index(0))), Instance(b, [3, 34, .. Number(42)]), Struct())).LobbyAttributes;
        Assert.HasCount(4, lobby.Definitions);
        Assert.HasCount(6, lobby.Instances);
        Assert.IsNull(lobby.Definitions[2].Key);
        Assert.IsNull(lobby.Instances[1].Key);
        Assert.AreSame(lobby.Instances[0], lobby.FindInstance(new(1, 2)));
        Assert.IsNull(lobby.FindInstance(new(3, 2)));
        Assert.IsNull(lobby.FindInstance(new(4, 2)));
        foreach (LobbyAttributeInstance instance in lobby.Instances.Take(3))
        {
            Assert.IsNull(instance.Definition);
            Assert.AreEqual(BigInteger.Zero, instance.Selections.Single().Index);
            Assert.IsNull(instance.Selections.Single().Code);
        }

        Assert.AreSame(lobby.Definitions[3], lobby.Instances[3].Definition);
        Assert.AreEqual(new SummaryVariant(17, null), lobby.Instances[4].Variant);
        Assert.AreEqual(new BigInteger(42), lobby.Instances[4].Raw.GetField("m_data")?.Child?.Number);
        Assert.IsEmpty(lobby.Instances[4].Selections);
        Assert.IsNull(lobby.Instances[5].Variant);
        Assert.IsEmpty(lobby.Instances[5].Selections);
    }

    /// <summary>Absent fields, invalid indexes and missing codes are distinguishable from option zero.</summary>
    [TestMethod]
    public void PreservesUnresolvedSelections()
    {
        SummaryLobbyAttributes empty = GameSummaryParser.Parse(Minimal()).LobbyAttributes;
        Assert.IsEmpty(empty.Definitions);
        Assert.IsEmpty(empty.Instances);
        byte[] key = Handle(1, 2);
        byte[] definition = Struct((0, key), (1, Array(Struct())), (8, Game(Index(0))));
        LobbyAttributeInstance instance = Parse(Array(), Array(definition), Array(Instance(key,
            Slots(Struct(), Index(-1), Index(ulong.MaxValue), Struct((0, Number(0)), (1, [6, 1]))))))
            .LobbyAttributes.Instances.Single();
        Assert.HasCount(4, instance.Selections);
        Assert.IsNull(instance.Selections[0].Index);
        Assert.IsNull(instance.Selections[0].Baked);
        Assert.AreEqual(BigInteger.MinusOne, instance.Selections[1].Index);
        Assert.AreEqual(new BigInteger(ulong.MaxValue), instance.Selections[2].Index);
        Assert.IsTrue(instance.Selections.Take(3).All(item => item.Entry is null));
        Assert.IsTrue(instance.Selections[3].Baked);
        Assert.IsNotNull(instance.Selections[3].Entry);
        Assert.IsNull(instance.Selections[3].Code);
    }

    private static LobbyAttributeKey Key(JsonElement handle) =>
        new(handle.GetProperty("m_nameSpace").GetInt32(), handle.GetProperty("m_id").GetInt32());

    private static void AssertText(JsonElement value, SummaryStringReference? actual)
    {
        JsonElement text = value.GetProperty("m_visual").GetProperty("m_text");
        Assert.AreEqual(new BigInteger(text.GetProperty("m_fileIndex").GetInt32()), actual?.FileIndex);
        Assert.AreEqual(new BigInteger(text.GetProperty("m_id").GetInt32()), actual?.Id);
    }

    private static GameSummary Parse(byte[] players, byte[] definitions, byte[] instances)
    {
        byte[] data = Struct((3, players), (5, definitions), (6, Struct((6, instances))));
        return GameSummaryParser.Parse(Container([.. data, .. Struct(), .. Struct()]));
    }

    private static byte[] Player(BigInteger scope) => Struct((0, Struct((0, Number(scope)))));
    private static byte[] Handle(BigInteger space, int id) => Struct((0, Number(space)), (1, Number(id)));
    private static byte[] Definition(byte[] handle, byte code) =>
        Struct((0, handle), (1, Array(Struct((0, [7, 0, 255, code, 0])))));
    private static byte[] Instance(byte[] handle, byte[] data) => Struct((0, handle), (1, data));
    private static byte[] Game(byte[] value) => [3, 0, .. value];
    private static byte[] Slots(params byte[][] values) => [3, 2, .. Array(values)];
    private static byte[] Index(BigInteger index) => Struct((0, Number(index)));
}

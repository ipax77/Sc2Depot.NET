using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Sc2GameSummary.Bsn;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Checks embedded catalog selection, references, and schema validation.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class BsnSchemaTests
{
    /// <summary>Protects the byte-exact pinned schema and its embedded upstream notice.</summary>
    [TestMethod]
    public void EmbeddedSchemaMatchesPinnedBytes()
    {
        using Stream? schema = typeof(BsnSchema).Assembly.GetManifestResourceStream("Sc2GameSummary.Schema96921.json");
        Assert.IsNotNull(schema);
        Assert.AreEqual("08cab46f97eb8357e84feab72d2211a8ba335eb0eba4e4720ec8013dd3a8cc7e",
            Convert.ToHexStringLower(SHA256.HashData(schema)));
        using Stream? license = typeof(BsnSchema).Assembly.GetManifestResourceStream("Sc2GameSummary.SchemaLicense.txt");
        Assert.IsNotNull(license);
        using StreamReader reader = new(license);
        StringAssert.Contains(reader.ReadToEnd(), "Copyright (c) 2026 Talv", StringComparison.Ordinal);
    }

    /// <summary>Loads the two pinned catalogs without files, Python, or network access.</summary>
    [TestMethod]
    public void LoadsPinnedCatalogs()
    {
        BsnSchema client = BsnSchema.LoadPinned();
        Assert.AreEqual(96921, client.Build);
        Assert.AreEqual("Battlenet_Client", client.Catalog);
        Assert.AreEqual(559, client.TypeCount);
        Assert.AreEqual(3508, client.TypeId("Battlenet::S2Game::Summary::Data"));
        Assert.AreEqual(11, client.Resolve(3508).Members.Count);
        Assert.AreEqual(BsnKind.Struct, client.Resolve(3509).Kind);
        Assert.AreSame(client, BsnSchema.LoadPinned());

        BsnSchema basic = BsnSchema.LoadPinned("Battlenet");
        Assert.AreEqual(297, basic.TypeCount);
        Assert.AreEqual(7100, basic.TypeId("Battlenet::S2Map::Header"));
        Assert.ThrowsExactly<ArgumentException>(() => BsnSchema.LoadPinned("Unknown"));
        Assert.ThrowsExactly<ArgumentException>(() => client.TypeId("Unknown"));
    }

    /// <summary>Verifies the real Watcher variant uses no payload and preserves the next value.</summary>
    [TestMethod]
    public void PinnedWatcherChoiceHasNoPayload()
    {
        BsnSchema schema = BsnSchema.LoadPinned();
        BsnDecoder decoder = new(schema, new byte[] { 3, 2, 9, 14 });
        BsnChoiceValue choice = (BsnChoiceValue)decoder.ReadValue(schema.TypeId("Battlenet::S2Game::Summary::Role")).Value!;
        Assert.AreEqual("Watcher", choice.Name);
        Assert.AreEqual(BsnWireTag.Null, choice.Value.Tag);
        Assert.AreEqual(2, decoder.Position);
        Assert.AreEqual(new System.Numerics.BigInteger(7), decoder.ReadValue(schema.TypeId("Battlenet::u32")).Value);
        Assert.AreEqual(4, decoder.Position);
    }

    /// <summary>Resolves indirection without treating it as a wire array or changing integer bases.</summary>
    [TestMethod]
    public void ResolvesAliasesAndRawIntegerBases()
    {
        BsnSchema schema = BsnTestSchema.Instance;
        Assert.AreSame(schema.Resolve(1), schema.Resolve(15));
        Assert.AreEqual(15, schema.TypeId("Alias"));

        BsnSchema bounded = BsnTestSchema.LoadTypes("""
            {"typeId":1,"kind":"Int","bounds":{"base":2,"bound":5}}
            """);
        BsnDecoder decoder = new(bounded, new byte[] { 9, 4 }, strictSchemaBounds: true);
        Assert.AreEqual(new System.Numerics.BigInteger(2), decoder.ReadValue(1).Value);
        Assert.ThrowsExactly<InvalidDataException>(() => new BsnDecoder(bounded, new byte[] { 9, 0 }, strictSchemaBounds: true).ReadValue(1));
    }

    /// <summary>Rejects broken schema definitions before decoding data.</summary>
    /// <param name="definitions">The invalid synthetic type definitions.</param>
    [TestMethod]
    [DataRow("{\"typeId\":1,\"kind\":\"Unknown\"}")]
    [DataRow("{\"typeId\":1,\"kind\":\"0\"}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Struct\",\"fields\":[{\"tag\":0,\"name\":\"same\",\"typeId\":1},{\"tag\":1,\"name\":\"same\",\"typeId\":1}]}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Struct\",\"fields\":[{\"tag\":0,\"name\":\"one\",\"typeId\":1},{\"tag\":0,\"name\":\"two\",\"typeId\":1}]}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Int\"},{\"typeId\":1,\"kind\":\"Int\"}")]
    [DataRow("{\"typeId\":1,\"kind\":\"DynArray\",\"innerTypeId\":1}")]
    [DataRow("{\"typeId\":1,\"kind\":\"DynArray\",\"innerTypeId\":2},{\"typeId\":2,\"kind\":\"DynArray\",\"innerTypeId\":1}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Optional\",\"innerTypeId\":2}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Array\"}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Int\",\"bounds\":{\"base\":2,\"bound\":1}}")]
    [DataRow("{\"typeId\":1,\"kind\":\"Struct\",\"fields\":[{\"tag\":0,\"name\":\"field\",\"typeId\":2}]}")]
    public void RejectsMalformedSchemas(string definitions)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => BsnTestSchema.LoadTypes(definitions));
    }

    /// <summary>Recursive concrete types are valid and absent fields are not recursively invented.</summary>
    [TestMethod]
    public void RecursiveStructAbsenceDoesNotExpandDefaults()
    {
        BsnStructValue value = (BsnStructValue)new BsnDecoder(BsnTestSchema.Instance, new byte[] { 5, 0 }).ReadValue(20).Value!;
        Assert.HasCount(0, value.Fields);
        Assert.HasCount(1, value.MissingFields);
        Assert.IsNull(value.MissingFields[0].DefaultValue);
    }
}

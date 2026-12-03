using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Sc2GameSummary.Bsn;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Exercises BSN wire grammar independently of the real summary corpus.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class BsnDecoderTests
{
    /// <summary>Checks sign-magnitude encoding, continuation groups, and full unsigned 64-bit values.</summary>
    /// <param name="hex">The independently encoded wire bytes.</param>
    /// <param name="number">The expected decimal integer.</param>
    [TestMethod]
    [DataRow("0900", "0")]
    [DataRow("0901", "0")]
    [DataRow("0902", "1")]
    [DataRow("0903", "-1")]
    [DataRow("097e", "63")]
    [DataRow("098001", "64")]
    [DataRow("098101", "-64")]
    [DataRow("09feffffffffffffffff01", "9223372036854775807")]
    [DataRow("0981808080808080808002", "-9223372036854775808")]
    [DataRow("09feffffffffffffffff03", "18446744073709551615")]
    [DataRow("09ffffffffffffffffff03", "-18446744073709551615")]
    [DataRow("098000", "0")]
    public void ReadsIntegersWithoutNarrowing(string hex, string number)
    {
        ArgumentNullException.ThrowIfNull(hex);
        BsnDecoder decoder = Decoder(hex);
        BsnNode value = decoder.ReadValue(1);
        Assert.AreEqual(BigInteger.Parse(number, CultureInfo.InvariantCulture), value.Value);
        Assert.AreEqual(hex.Length / 2, decoder.Position);
        CollectionAssert.AreEqual(Convert.FromHexString(hex), value.WireBytes.ToArray());
    }

    /// <summary>Checks FourCC order, IEEE byte order, and preservation of non-finite bit patterns.</summary>
    [TestMethod]
    public void ReadsBigEndianScalars()
    {
        BsnNode code = Decoder("0700576f4c").ReadValue(3);
        CollectionAssert.AreEqual(new byte[] { 0, 0x57, 0x6f, 0x4c }, ((ReadOnlyMemory<byte>)code.Value!).ToArray());
        Assert.AreEqual(1.5f, Decoder("073fc00000").ReadValue(4).Value);
        Assert.AreEqual(-2.5, Decoder("08c004000000000000").ReadValue(5).Value);
        BsnNode nan = Decoder("077fc01234").ReadValue(4);
        Assert.IsTrue(float.IsNaN((float)nan.Value!));
        Assert.AreEqual("077fc01234", Convert.ToHexStringLower(nan.WireBytes.Span));
    }

    /// <summary>Retains arbitrary blobs, string bytes, and unused bit-array padding bits.</summary>
    [TestMethod]
    public void PreservesByteSequences()
    {
        CollectionAssert.AreEqual(new byte[] { 0, 255, 128 }, ((ReadOnlyMemory<byte>)Decoder("020600ff80").ReadValue(6).Value!).ToArray());
        BsnNode text = Decoder("0202ff").ReadValue(7);
        CollectionAssert.AreEqual(new byte[] { 255 }, ((ReadOnlyMemory<byte>)text.Value!).ToArray());
        BsnBits bits = (BsnBits)Decoder("011281ff").ReadValue(9).Value!;
        Assert.AreEqual(9, bits.Count);
        CollectionAssert.AreEqual(new byte[] { 0x81, 0xff }, bits.Bytes.ToArray());
        Assert.AreEqual((byte)1, Decoder("0601").ReadValue(2).Value);
    }

    /// <summary>Confirms Null choices and Null array elements consume no value bytes.</summary>
    [TestMethod]
    public void NullValuesDoNotConsumeFollowingValues()
    {
        BsnDecoder decoder = Decoder("0300090e");
        BsnNode choiceNode = decoder.ReadValue(13);
        BsnChoiceValue choice = (BsnChoiceValue)choiceNode.Value!;
        Assert.AreEqual("Watcher", choice.Name);
        Assert.AreEqual(BsnWireTag.Null, choice.Value.Tag);
        Assert.AreEqual(2, choice.Value.Offset);
        Assert.AreEqual(2, choice.Value.End);
        Assert.AreEqual(new BigInteger(7), decoder.ReadValue(1).Value);

        BsnDecoder arrayDecoder = Decoder("00060902");
        BsnNode[] items = (BsnNode[])arrayDecoder.ReadValue(18).Value!;
        Assert.HasCount(3, items);
        Assert.IsTrue(items.All(item => item.Offset == 2 && item.End == 2));
        Assert.AreEqual(BigInteger.One, arrayDecoder.ReadValue(1).Value);
        Assert.AreEqual(0, Decoder("").ReadValue(10).End);
    }

    /// <summary>Separates missing fields, explicit optional absence, and trusted supplied defaults.</summary>
    [TestMethod]
    public void PreservesAbsenceAndExplicitDefaults()
    {
        BsnNode fallback = Decoder("090e").ReadValue(1);
        Dictionary<BsnFieldKey, BsnNode> defaults = new() { [new(14, 0)] = fallback };
        BsnDecoder decoder = new(BsnTestSchema.Instance, Convert.FromHexString("0502020400"), fieldDefaults: defaults);
        BsnStructValue value = (BsnStructValue)decoder.ReadValue(14).Value!;
        Assert.HasCount(1, value.Fields);
        Assert.AreEqual("optional", value.Fields[0].Name);
        Assert.IsNull(value.Fields[0].Value.Value);
        Assert.HasCount(3, value.MissingFields);
        Assert.AreSame(fallback, value.MissingFields.Single(field => field.Field.Tag == 0).DefaultValue);
        Assert.IsNull(value.MissingFields.Single(field => field.Field.Tag == 2).DefaultValue);
        Assert.AreEqual(5, decoder.Position);

        BsnStructValue present = (BsnStructValue)new BsnDecoder(BsnTestSchema.Instance,
            Convert.FromHexString("0502000900"), fieldDefaults: defaults).ReadValue(14).Value!;
        Assert.AreEqual(BigInteger.Zero, present.Fields[0].Value.Value);
        Assert.IsFalse(present.MissingFields.Any(field => field.Field.Tag == 0));

        BsnStructValue empty = (BsnStructValue)Decoder("0500").ReadValue(14).Value!;
        Assert.HasCount(4, empty.MissingFields);
        Assert.IsTrue(empty.MissingFields.All(field => field.DefaultValue is null));
    }

    /// <summary>Unknown fields and variants retain tags, nested values, and original bytes.</summary>
    [TestMethod]
    public void PreservesUnknownFieldsAndChoices()
    {
        // Unknown signed field -1 is an array; known field 0 follows it.
        BsnNode node = Decoder("05040300020904000906").ReadValue(14);
        BsnStructValue structure = (BsnStructValue)node.Value!;
        Assert.AreEqual(new BigInteger(-1), structure.Fields[0].Tag);
        Assert.IsNull(structure.Fields[0].Name);
        Assert.IsNull(structure.Fields[0].Value.Type);
        Assert.AreEqual(new BigInteger(2), ((BsnNode[])structure.Fields[0].Value.Value!)[0].Value);
        Assert.AreEqual("number", structure.Fields[1].Name);
        Assert.AreEqual(new BigInteger(3), structure.Fields[1].Value.Value);
        Assert.AreEqual(10, node.End);

        BsnChoiceValue unknown = (BsnChoiceValue)Decoder("03060908", strict: true).ReadValue(13).Value!;
        Assert.AreEqual(new BigInteger(3), unknown.Tag);
        Assert.IsNull(unknown.Name);
        Assert.AreEqual(new BigInteger(4), unknown.Value.Value);
        BsnEnumValue known = (BsnEnumValue)Decoder("0902").ReadValue(17).Value!;
        Assert.AreEqual("First", known.Name);
        BsnEnumValue future = (BsnEnumValue)Decoder("0912", strict: true).ReadValue(17).Value!;
        Assert.AreEqual(new BigInteger(9), future.Number);
        Assert.IsNull(future.Name);
    }

    /// <summary>Tests byte limits separately from optional numeric and length schema checks.</summary>
    /// <param name="typeId">The expected schema type.</param>
    /// <param name="hex">Valid wire data outside the type's declared bounds.</param>
    [TestMethod]
    [DataRow(1, "0916")]
    [DataRow(6, "020a0102030405")]
    [DataRow(7, "02046162")]
    [DataRow(8, "0206616263")]
    [DataRow(9, "01140000")]
    [DataRow(12, "0006090009000900")]
    [DataRow(13, "03080900")]
    [DataRow(17, "0916")]
    public void SchemaBoundsAreOptIn(int typeId, string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        BsnNode value = Decoder(hex).ReadValue(typeId);
        Assert.AreEqual(hex.Length / 2, value.End);
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder(hex, strict: true).ReadValue(typeId));
    }

    /// <summary>String bounds count Unicode scalars, not UTF-8 bytes or UTF-16 code units.</summary>
    [TestMethod]
    public void StrictStringsUseUnicodeScalarCounts()
    {
        Assert.AreEqual(6, Decoder("0208f09f9880", strict: true).ReadValue(7).End);
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0202ff", strict: true).ReadValue(7));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0204c3a9", strict: true).ReadValue(8));
    }

    /// <summary>Rejects malformed tags, counts, flags, ordering, and ambiguous unknown Null variants.</summary>
    /// <param name="typeId">The expected schema type.</param>
    /// <param name="hex">The malformed input.</param>
    [TestMethod]
    [DataRow(1, "0a")]
    [DataRow(1, "0601")]
    [DataRow(2, "0602")]
    [DataRow(11, "0402")]
    [DataRow(12, "0001")]
    [DataRow(12, "0003")]
    [DataRow(9, "0101")]
    [DataRow(6, "0201")]
    [DataRow(14, "0501")]
    [DataRow(14, "0504000900000900")]
    [DataRow(14, "0504020400000900")]
    [DataRow(13, "0306")]
    public void RejectsMalformedWireData(int typeId, string hex)
    {
        foreach (bool strict in new[] { false, true })
        {
            InvalidDataException failure = Assert.ThrowsExactly<InvalidDataException>(() => Decoder(hex, strict).ReadValue(typeId));
            StringAssert.Contains(failure.Message, "BSN offset", StringComparison.Ordinal);
        }
    }

    /// <summary>Checks every strict prefix of each payload-bearing wire kind.</summary>
    /// <param name="typeId">The expected schema type.</param>
    /// <param name="hex">The complete valid value.</param>
    [TestMethod]
    [DataRow(1, "098001")]
    [DataRow(2, "0601")]
    [DataRow(3, "0741424344")]
    [DataRow(4, "073fc00000")]
    [DataRow(5, "083ff0000000000000")]
    [DataRow(6, "020400ff")]
    [DataRow(9, "011281ff")]
    [DataRow(11, "04010902")]
    [DataRow(12, "000409020904")]
    [DataRow(13, "03020902")]
    [DataRow(14, "0502000902")]
    public void RejectsTruncatedValues(int typeId, string hex)
    {
        byte[] bytes = Convert.FromHexString(hex);
        Assert.AreEqual(bytes.Length, Decoder(hex).ReadValue(typeId).End);
        for (int length = 0; length < bytes.Length; length++)
        {
            ReadOnlyMemory<byte> prefix = bytes.AsMemory(0, length);
            Assert.ThrowsExactly<InvalidDataException>(() => new BsnDecoder(BsnTestSchema.Instance, prefix).ReadValue(typeId));
        }
    }

    /// <summary>Limits work even when schema bounds are permissive or arrays contain zero-byte Nulls.</summary>
    /// <param name="strict">Whether schema bounds are enabled.</param>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ResourceLimitsAreAlwaysEnforced(bool strict)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0900", strict, new() { MaxInputBytes = 1 }));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("02040000", strict, new() { MaxBlobBytes = 1 }).ReadValue(6));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("01120000", strict, new() { MaxBlobBytes = 1 }).ReadValue(9));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0004", strict, new() { MaxCollectionLength = 1 }).ReadValue(18));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0004", strict, new() { MaxNodes = 2 }).ReadValue(18));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0500", strict, new() { MaxNodes = 4 }).ReadValue(14));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0500", strict, new() { MaxCollectionLength = 3 }).ReadValue(14));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("098000", strict, new() { MaxVarintBytes = 1 }).ReadValue(1));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("040104010400", strict, new() { MaxDepth = 1 }).ReadValue(19));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("00feffffffffffffffff03", strict).ReadValue(18));
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("098080808080808080808000", strict).ReadValue(1));
    }

    /// <summary>Budgets include consecutive roots, and their exact boundaries remain visible.</summary>
    [TestMethod]
    public void TracksCursorAndCumulativeBudget()
    {
        BsnDecoder decoder = Decoder("09000902", limits: new() { MaxNodes = 2, MaxDepth = 0, MaxInputBytes = 4 });
        Assert.AreEqual(0, decoder.ReadValue(15).Offset);
        BsnNode second = decoder.ReadValue(1);
        Assert.AreEqual(2, second.Offset);
        Assert.AreEqual(4, second.End);
        Assert.ThrowsExactly<InvalidDataException>(() => decoder.ReadValue(10));
        Assert.AreEqual(4, decoder.Position);

        BsnDecoder recursive = Decoder("040104010400", limits: new() { MaxDepth = 2, MaxNodes = 3 });
        Assert.AreEqual(6, recursive.ReadValue(19).End);
    }

    /// <summary>Generic fallback preserves raw primitive values and obeys the same budgets.</summary>
    [TestMethod]
    public void GenericFallbackIsBoundedAndLossless()
    {
        BsnDecoder decoder = Decoder("06020741424344080102030405060708");
        Assert.AreEqual((byte)2, decoder.ReadRawValue().Value);
        BsnNode four = decoder.ReadRawValue();
        Assert.IsNull(four.Type);
        Assert.AreEqual("41424344", Convert.ToHexStringLower(((ReadOnlyMemory<byte>)four.Value!).Span));
        Assert.AreEqual("0102030405060708", Convert.ToHexStringLower(((ReadOnlyMemory<byte>)decoder.ReadRawValue().Value!).Span));

        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("00020600", limits: new() { MaxNodes = 1 }).ReadRawValue());
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("04010400", limits: new() { MaxDepth = 0 }).ReadRawValue());
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("02040000", limits: new() { MaxBlobBytes = 1 }).ReadRawValue());
        Assert.ThrowsExactly<InvalidDataException>(() => Decoder("0504000600000600").ReadRawValue());
    }

    /// <summary>Rejects invalid configuration before decoding input.</summary>
    [TestMethod]
    public void RejectsInvalidConfiguration()
    {
        BsnDecoderLimits[] invalid =
        [
            new() { MaxInputBytes = -1 }, new() { MaxDepth = -1 }, new() { MaxDepth = 129 },
            new() { MaxNodes = 0 }, new() { MaxCollectionLength = -1 }, new() { MaxBlobBytes = -1 },
            new() { MaxVarintBytes = 0 }, new() { MaxVarintBytes = 129 },
        ];
        foreach (BsnDecoderLimits limits in invalid)
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Decoder("", limits: limits));
        }

        Dictionary<BsnFieldKey, BsnNode> defaults = new() { [new(14, 0)] = Decoder("0601").ReadValue(2) };
        Assert.ThrowsExactly<ArgumentException>(() => new BsnDecoder(BsnTestSchema.Instance, ReadOnlyMemory<byte>.Empty, fieldDefaults: defaults));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Decoder("").ReadValue(999));
    }

    private static BsnDecoder Decoder(string hex, bool strict = false, BsnDecoderLimits? limits = null) =>
        new(BsnTestSchema.Instance, Convert.FromHexString(hex), limits, strict);
}

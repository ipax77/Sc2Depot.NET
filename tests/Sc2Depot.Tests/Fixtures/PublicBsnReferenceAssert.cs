using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Sc2Depot.Tests.Fixtures;

// Compare the public tree directly with preserved upstream output; never generate expectations.
internal static class PublicBsnReferenceAssert
{
    internal static void Matches(JsonElement expected, SummaryValue actual, ReadOnlyMemory<byte> payload)
    {
        Assert.IsTrue(actual.Offset >= 0 && actual.End >= actual.Offset && actual.End <= payload.Length);
        Assert.IsTrue(actual.WireBytes.Span.SequenceEqual(payload.Span[actual.Offset..actual.End]));
        if (actual.Fields is IReadOnlyList<SummaryField> fields)
        {
            Assert.AreEqual(expected.EnumerateObject().Count(), fields.Count);
            foreach (SummaryField field in fields)
            {
                string key = field.Name ?? (actual.TypeKind is null ? "" : "#") + field.Tag.ToString(CultureInfo.InvariantCulture);
                Child(expected.GetProperty(key), field.Value, actual, payload);
            }
        }
        else if (actual.Items is IReadOnlyList<SummaryValue> items)
        {
            Assert.AreEqual(expected.GetArrayLength(), items.Count);
            for (int index = 0; index < items.Count; index++)
            {
                Child(expected[index], items[index], actual, payload);
            }
        }
        else if (actual.Variant is SummaryVariant variant)
        {
            string key = variant.Name ?? "#" + variant.Tag.ToString(CultureInfo.InvariantCulture);
            Assert.AreEqual(1, expected.EnumerateObject().Count());
            Assert.IsNotNull(actual.Child);
            Child(expected.GetProperty(key), actual.Child, actual, payload);
        }
        else if (actual.WireTag == 4)
        {
            if (actual.Child is SummaryValue child)
            {
                Child(expected, child, actual, payload);
            }
            else
            {
                Assert.AreEqual(JsonValueKind.Null, expected.ValueKind);
            }
        }
        else if (actual.Enum is SummaryEnumValue enumeration && enumeration.Name is not null)
        {
            Assert.AreEqual(2, expected.EnumerateObject().Count());
            Assert.AreEqual(expected.GetProperty("$enum").GetString(), enumeration.Name);
            Assert.AreEqual(Integer(expected.GetProperty("value")), enumeration.Value);
        }
        else if (actual.Number is BigInteger number)
        {
            Assert.AreEqual(Integer(expected), number);
        }
        else if (actual.Boolean is bool boolean)
        {
            Assert.AreEqual(expected.GetBoolean(), boolean);
        }
        else if (actual.FloatingPoint is double floatingPoint)
        {
            Assert.AreEqual(expected.GetDouble(), floatingPoint);
        }
        else if (actual.BitCount is int count)
        {
            Assert.AreEqual(2, expected.EnumerateObject().Count());
            Assert.AreEqual(expected.GetProperty("$bits").GetInt32(), count);
            Assert.AreEqual(expected.GetProperty("hex").GetString(), Convert.ToHexStringLower(actual.Bytes!.Value.Span));
        }
        else if (actual.Bytes is ReadOnlyMemory<byte> bytes)
        {
            if (expected.ValueKind == JsonValueKind.String)
            {
                Encoding encoding = actual.FourCC is null ? Encoding.UTF8 : Encoding.Latin1;
                Assert.IsTrue(bytes.Span.SequenceEqual(encoding.GetBytes(expected.GetString()!)));
            }
            else
            {
                Assert.AreEqual(1, expected.EnumerateObject().Count());
                Assert.AreEqual(expected.GetProperty("$hex").GetString(), Convert.ToHexStringLower(bytes.Span));
            }
        }
        else
        {
            Assert.AreEqual(-1, actual.WireTag, "Unexpected unhandled public value kind.");
            Assert.AreEqual(JsonValueKind.Null, expected.ValueKind);
        }
    }

    private static BigInteger Integer(JsonElement value) => BigInteger.Parse(value.GetRawText(), CultureInfo.InvariantCulture);

    private static void Child(JsonElement expected, SummaryValue child, SummaryValue parent, ReadOnlyMemory<byte> payload)
    {
        Assert.IsTrue(child.Offset >= parent.Offset && child.End <= parent.End);
        Matches(expected, child, payload);
    }
}

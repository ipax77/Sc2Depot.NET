using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Sc2GameSummary.Bsn;

namespace Sc2GameSummary.Tests.Fixtures;

// Compare directly with the preserved Python named JSON, without producing or
// replacing expectations. Missing/default fields are not serialized by Python.
internal static class BsnReferenceAssert
{
    internal static void Matches(JsonElement expected, BsnNode actual, ReadOnlyMemory<byte> payload, string path)
    {
        Assert.IsTrue(actual.Offset >= 0 && actual.End >= actual.Offset && actual.End <= payload.Length, path);
        Assert.IsTrue(actual.WireBytes.Span.SequenceEqual(payload.Span[actual.Offset..actual.End]), path);
        switch (actual.Value)
        {
            case null:
                Assert.AreEqual(JsonValueKind.Null, expected.ValueKind, path);
                break;
            case BsnStructValue structure:
                Assert.AreEqual(structure.Fields.Length, expected.EnumerateObject().Count(), path);
                foreach (BsnFieldValue field in structure.Fields)
                {
                    string key = field.Name ?? (actual.Type is null ? "" : "#") + Number(field.Tag);
                    Child(expected.GetProperty(key), field.Value, actual, payload, path + "." + key);
                }

                break;
            case BsnNode[] elements:
                Assert.AreEqual(elements.Length, expected.GetArrayLength(), path);
                for (int index = 0; index < elements.Length; index++)
                {
                    Child(expected[index], elements[index], actual, payload, $"{path}[{index}]");
                }

                break;
            case BsnChoiceValue choice:
                if (actual.Type is null)
                {
                    Assert.AreEqual(2, expected.EnumerateObject().Count(), path);
                    Assert.AreEqual(choice.Tag, Integer(expected.GetProperty("$choice")), path);
                    Child(expected.GetProperty("value"), choice.Value, actual, payload, path + ".value");
                }
                else
                {
                    Assert.AreEqual(1, expected.EnumerateObject().Count(), path);
                    string key = choice.Name ?? "#" + Number(choice.Tag);
                    Child(expected.GetProperty(key), choice.Value, actual, payload, path + "." + key);
                }

                break;
            case BsnNode optional:
                Child(expected, optional, actual, payload, path + "?");
                break;
            case BsnEnumValue enumeration:
                if (enumeration.Name is null)
                {
                    Assert.AreEqual(enumeration.Number, Integer(expected), path);
                }
                else
                {
                    Assert.AreEqual(2, expected.EnumerateObject().Count(), path);
                    Assert.AreEqual(enumeration.Name, expected.GetProperty("$enum").GetString(), path);
                    Assert.AreEqual(enumeration.Number, Integer(expected.GetProperty("value")), path);
                }

                break;
            case BigInteger integer:
                Assert.AreEqual(integer, Integer(expected), path);
                break;
            case byte value:
                if (actual.Type?.Kind == BsnKind.Bool)
                {
                    Assert.AreEqual(value != 0, expected.GetBoolean(), path);
                }
                else
                {
                    Assert.AreEqual(value, expected.GetByte(), path);
                }

                break;
            case float value:
                Assert.AreEqual((double)value, expected.GetDouble(), path);
                break;
            case double value:
                Assert.AreEqual(value, expected.GetDouble(), path);
                break;
            case BsnBits bits:
                Assert.AreEqual(2, expected.EnumerateObject().Count(), path);
                Assert.AreEqual(bits.Count, expected.GetProperty("$bits").GetInt32(), path);
                Assert.AreEqual(Convert.ToHexStringLower(bits.Bytes.Span), expected.GetProperty("hex").GetString(), path);
                break;
            case ReadOnlyMemory<byte> bytes:
                if (expected.ValueKind == JsonValueKind.String)
                {
                    Encoding encoding = actual.Type?.Kind == BsnKind.FourCC ? Encoding.Latin1 : Encoding.UTF8;
                    Assert.IsTrue(bytes.Span.SequenceEqual(encoding.GetBytes(expected.GetString()!)), path);
                }
                else
                {
                    string key = actual.Type is null && actual.Tag == BsnWireTag.Bytes4 ? "$u32"
                        : actual.Type is null && actual.Tag == BsnWireTag.Bytes8 ? "$u64" : "$hex";
                    Assert.AreEqual(1, expected.EnumerateObject().Count(), path);
                    Assert.AreEqual(Convert.ToHexStringLower(bytes.Span), expected.GetProperty(key).GetString(), path);
                }

                break;
            default:
                Assert.Fail($"Unsupported node at {path}: {actual.Value.GetType()}");
                break;
        }
    }

    private static void Child(JsonElement expected, BsnNode child, BsnNode parent,
        ReadOnlyMemory<byte> payload, string path)
    {
        Assert.IsTrue(child.Offset >= parent.Offset && child.End <= parent.End, path);
        Matches(expected, child, payload, path);
    }

    private static BigInteger Integer(JsonElement element) => BigInteger.Parse(element.GetRawText(), CultureInfo.InvariantCulture);

    private static string Number(BigInteger value) => value.ToString(CultureInfo.InvariantCulture);
}

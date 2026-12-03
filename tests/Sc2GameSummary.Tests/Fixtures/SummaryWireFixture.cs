using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;

namespace Sc2GameSummary.Tests.Fixtures;

// Test-only wire builder. Tags below are explicit pinned schema facts; no runtime
// encoder or schema-driven expectation generation is used by these tests.
internal static class SummaryWireFixture
{
    internal static byte[] Container(byte[] payload)
    {
        using MemoryStream output = new();
        byte[] header = new byte[16];
        "ZpmC"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(8), (ulong)payload.Length);
        output.Write(header);
        using (ZLibStream compressor = new(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            compressor.Write(payload);
        }

        return output.ToArray();
    }

    internal static byte[] Payload()
    {
        byte[] empty = PlayerObject(9, Choice(2, [6, 0]));
        byte[] computer = PlayerObject(4, Choice(1, [6, 1]));
        byte[] human = Human();
        byte[] unknown = PlayerObject(77, Choice(17, Struct((99, Number(ulong.MaxValue)))));
        byte[] players = Array(
            Player(empty, Choice(0, Struct((0, Number(3)))), [4, 0]),
            Player(computer, Choice(0, Struct((0, Number(1)))), [4, 1, 7, 84, 101, 114, 114]),
            // Watcher has a zero-byte Null child, followed immediately by race.
            Player(human, Choice(1, []), [4, 1, 7, 80, 114, 111, 116]),
            Player(unknown, Choice(12, [2, 4, 255, 0]), [4, 0]),
            Player(human, Choice(0, Struct((0, Number(29)))), [4, 1, 7, 65, 66, 0, 255]),
            Struct());
        byte[] map = Struct((0, Number(999)), (1, [7, 70, 97, 115, 114]),
            (3, Array(Struct((0, Struct((0, Number(ulong.MaxValue)), (1, Number(-7)))), (1, Number(14))))));
        byte[] data = Struct((0, map),
            (2, Struct((0, Number(123)), (1, Number(456)), (2, Number(-9876543210)))),
            (3, players), (7, Number(ulong.MaxValue)), (8, Number(-123456789012345)),
            (90, Struct((0, Number(-42)), (1, [8, 255, 1, 2, 3, 4, 5, 6, 7]),
                (2, [1, 18, 129, 255]), (3, [0, 2, 6, 255]), (4, [4, 0]))));
        return [.. data, .. Struct(), .. Struct((0, Array(human, empty, computer))), .. Struct()];
    }

    internal static byte[] Minimal() => Container([5, 0, 5, 0, 5, 0]);

    private static byte[] Player(byte[] identity, byte[] role, byte[] race) => Struct((0, identity), (1, role), (2, race));

    private static byte[] PlayerObject(int scope, byte[] choice) => Struct((0, Number(scope)), (1, choice));

    private static byte[] Human() => PlayerObject(2, Choice(0, Struct((0,
        Struct((0, Number(2)), (1, [7, 0, 0, 83, 50]), (2, Number(1)), (3, Number(ulong.MaxValue)))))));

    private static byte[] Choice(int tag, byte[] child) => [3, .. Vint(tag), .. child];

    internal static byte[] Number(BigInteger number) => [9, .. Vint(number)];

    internal static byte[] Array(params byte[][] children) => [0, .. Vint(children.Length), .. children.SelectMany(child => child)];

    internal static byte[] Struct(params (int Tag, byte[] Value)[] fields) =>
        [5, .. Vint(fields.Length), .. fields.SelectMany(member => Vint(member.Tag).Concat(member.Value))];

    private static byte[] Vint(BigInteger number)
    {
        BigInteger magnitude = BigInteger.Abs(number);
        List<byte> bytes = [];
        byte first = (byte)(((int)(magnitude & 63) << 1) | (number.Sign < 0 ? 1 : 0));
        magnitude >>= 6;
        bytes.Add((byte)(first | (magnitude.IsZero ? 0 : 128)));
        while (!magnitude.IsZero)
        {
            byte next = (byte)(magnitude & 127);
            magnitude >>= 7;
            bytes.Add((byte)(next | (magnitude.IsZero ? 0 : 128)));
        }

        return bytes.ToArray();
    }
}

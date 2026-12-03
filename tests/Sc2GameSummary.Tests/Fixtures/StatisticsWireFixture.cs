using System.Numerics;
using static Sc2GameSummary.Tests.Fixtures.SummaryWireFixture;

namespace Sc2GameSummary.Tests.Fixtures;

internal static class StatisticsWireFixture
{
    internal static byte[] Create()
    {
        byte[] empty = Struct((0, Number(12)), (1, [3, 4, 6, 0]));
        byte[] computer = Struct((0, Number(2)), (1, [3, 2, 6, 1]));
        byte[] human = Struct((0, Number(1)), (1, [3, 0, 5, 0]));
        byte[] summary = Struct((3, Array(
            Struct((0, human), (1, [3, 2])), Struct((0, empty)), Struct((0, computer)))));
        byte[] definitions = Struct((0, Array(
            Struct((0, [2, 2, 255]), (1, Handle(999, 7)),
                (2, Struct((0, [4, 1, .. Struct((1, Number(5)), (2, Number(99)))]))),
                (4, Number(3)), (5, Number(0)), (9, [4, 1, 7, 0, 255, 65, 66])),
            Definition(42, 7, 4), Definition(999, 7, 31), Definition(999, 8, 3),
            Struct((1, Struct((0, Number(42))))), Struct(), Definition(0, 0, 3),
            Definition(ulong.MaxValue, -1, 3))));
        byte[] series = Array(Array(), Array(
            Sample(0, 10),
            Struct((0, Number(-5)), (1, [4, 1, .. Number(ulong.MaxValue)]), (2, Number(10))),
            Struct((0, Number(ulong.MaxValue)), (1, [4, 1, .. Number(0)]), (2, Number(-7))),
            Struct(), Struct((0, Number(6)), (90, Number(42)))),
            Array(Sample(8, 1)), Array(), Array(Sample(9, 2)));
        byte[] firstInstances = Struct((0, Array(
            Instance(999, 7, series), Instance(42, 7, Array()),
            Instance(42, 99, Array(Array(Sample(0, 0)))),
            Struct((0, Struct((0, Number(42)))), (1, Array(Array(Sample(77, 1))))))));
        byte[] lastInstances = Struct((0, Array(
            Instance(999, 7, Array(Array(Sample(100, 1)))),
            Struct((1, Array(Array(Sample(88, 2))))),
            Instance(0, 0, Array(Array(Sample(0, 0)))),
            Instance(ulong.MaxValue, -1, Array(Array(Sample(99, 3)))),
            Struct((0, Handle(42, 100))))));
        return Container([.. summary, .. definitions, .. Struct((0, Array(empty, computer, human))),
            .. firstInstances, .. Struct((0, Array())), .. lastInstances]);
    }

    private static byte[] Handle(BigInteger space, BigInteger id) => Struct((0, Number(space)), (1, Number(id)));

    private static byte[] Definition(BigInteger space, BigInteger id, int form) => Struct((1, Handle(space, id)), (4, Number(form)));

    private static byte[] Instance(BigInteger space, BigInteger id, byte[] slots) => Struct((0, Handle(space, id)), (1, slots));

    private static byte[] Sample(BigInteger value, BigInteger time) => Struct((0, Number(value)), (1, [4, 0]), (2, Number(time)));
}

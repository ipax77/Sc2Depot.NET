using System.Diagnostics.CodeAnalysis;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Exercises the public input boundary, stream ownership, failures, and limits.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class GameSummaryParserTests
{
    /// <summary>Reads short chunks without seeking and leaves the input open at EOF.</summary>
    /// <param name="chunkSize">Maximum source bytes returned by each read.</param>
    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    [DataRow(81920)]
    public void ReadsNonSeekableStreamsAndLeavesThemOpen(int chunkSize)
    {
        byte[] container = SummaryWireFixture.Container(SummaryWireFixture.Payload());
        using ChunkedReadStream stream = new(container, chunkSize);
        GameSummary summary = GameSummaryParser.Parse(stream);
        Assert.AreEqual(6, summary.Players.Count);
        Assert.AreEqual(container.Length, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
        Assert.AreEqual(-1, stream.ReadByte());
        stream.Dispose();
        Assert.AreEqual("Watcher", summary.Players[2].Role?.Name);
    }

    /// <summary>Reads from the current position and owns data independently of the caller's stream.</summary>
    [TestMethod]
    public void ReadsOnlyRemainingStreamBytes()
    {
        byte[] container = SummaryWireFixture.Minimal();
        using MemoryStream stream = new([255, 254, .. container]);
        stream.Position = 2;
        GameSummary summary = GameSummaryParser.Parse(stream, new() { MaxContainerBytes = container.Length });
        Assert.AreEqual(3, summary.Roots.Count);
        Assert.AreEqual(stream.Length, stream.Position);
        Assert.IsTrue(stream.CanRead);
    }

    /// <summary>The source is read through EOF, so trailing bytes and concatenated containers cannot be ignored.</summary>
    [TestMethod]
    public void RejectsTrailingStreamContent()
    {
        byte[] container = SummaryWireFixture.Minimal();
        using ChunkedReadStream trailing = new([.. container, 0]);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(trailing));
        Assert.IsFalse(trailing.IsDisposed);
        using ChunkedReadStream concatenated = new([.. container, .. container]);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(concatenated));
        Assert.IsFalse(concatenated.IsDisposed);
    }

    /// <summary>Exact-size inputs work; oversized streams stop after at most one byte beyond the limit.</summary>
    [TestMethod]
    public void BoundsStreamReads()
    {
        byte[] container = SummaryWireFixture.Minimal();
        GameSummaryParseOptions exact = new() { MaxContainerBytes = container.Length };
        using ChunkedReadStream stream = new(container, int.MaxValue);
        Assert.AreEqual(3, GameSummaryParser.Parse(stream, exact).Roots.Count);
        using ChunkedReadStream oversized = new(new byte[1000], int.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(oversized, new() { MaxContainerBytes = 16 }));
        Assert.AreEqual(17, oversized.BytesRead);
        Assert.IsFalse(oversized.IsDisposed);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(container, exact with { MaxContainerBytes = container.Length - 1 }));
    }

    /// <summary>Caller I/O errors retain their identity and never transfer stream ownership.</summary>
    [TestMethod]
    public void PropagatesSourceFailuresWithoutClosing()
    {
        IOException expected = new("synthetic source failure");
        using ChunkedReadStream stream = new([], failure: expected);
        IOException actual = Assert.ThrowsExactly<IOException>(() => GameSummaryParser.Parse(stream));
        Assert.AreSame(expected, actual);
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Malformed container or BSN input fails through both entry points without closing a source.</summary>
    /// <param name="hex">Invalid container bytes, or payload bytes to compress.</param>
    /// <param name="wrap">Whether to wrap malformed BSN in a valid container.</param>
    [TestMethod]
    [DataRow("", false)]
    [DataRow("00010203", false)]
    [DataRow("", true)]
    [DataRow("05000500", true)]
    [DataRow("050005000500ff", true)]
    public void RejectsMalformedInputs(string hex, bool wrap)
    {
        byte[] bytes = Convert.FromHexString(hex);
        byte[] container = wrap ? SummaryWireFixture.Container(bytes) : bytes;
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(container));
        using ChunkedReadStream stream = new(container);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(stream));
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Options fail before reading any source bytes; public limits have the same valid ranges as the decoder.</summary>
    /// <param name="option">The invalid option case.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    [DataRow(8)]
    public void RejectsInvalidOptionsBeforeReading(int option)
    {
        GameSummaryParseOptions options = option switch
        {
            0 => new() { MaxContainerBytes = 15 },
            1 => new() { MaxPayloadBytes = -1 },
            2 => new() { MaxDepth = -1 },
            3 => new() { MaxDepth = 129 },
            4 => new() { MaxNodes = 0 },
            5 => new() { MaxCollectionLength = -1 },
            6 => new() { MaxBlobBytes = -1 },
            7 => new() { MaxVarintBytes = 0 },
            _ => new() { MaxVarintBytes = 129 },
        };
        using ChunkedReadStream stream = new(SummaryWireFixture.Minimal());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GameSummaryParser.Parse(stream, options));
        Assert.AreEqual(0, stream.BytesRead);
        Assert.IsFalse(stream.IsDisposed);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GameSummaryParser.Parse(SummaryWireFixture.Minimal(), options));
    }

    /// <summary>All exposed resource settings reach the decoder in both input overloads.</summary>
    /// <param name="option">The resource limit to exercise.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    public void EnforcesDecoderLimits(int option)
    {
        GameSummaryParseOptions options = option switch
        {
            0 => new() { MaxPayloadBytes = 1 },
            1 => new() { MaxDepth = 0 },
            2 => new() { MaxNodes = 1 },
            3 => new() { MaxCollectionLength = 1 },
            4 => new() { MaxBlobBytes = 1 },
            _ => new() { MaxVarintBytes = 1 },
        };
        byte[] container = SummaryWireFixture.Container(SummaryWireFixture.Payload());
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(container, options));
        using ChunkedReadStream stream = new(container);
        Assert.ThrowsExactly<InvalidDataException>(() => GameSummaryParser.Parse(stream, options));
        Assert.IsFalse(stream.IsDisposed);
    }

    /// <summary>Null and unreadable streams are caller errors.</summary>
    [TestMethod]
    public void RejectsUnavailableStreams()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => GameSummaryParser.Parse((Stream)null!));
        using ChunkedReadStream stream = new([]);
        stream.Dispose();
        Assert.ThrowsExactly<ArgumentException>(() => GameSummaryParser.Parse(stream));
    }
}

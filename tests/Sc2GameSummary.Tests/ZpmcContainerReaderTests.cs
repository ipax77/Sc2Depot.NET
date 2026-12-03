using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2GameSummary.Containers;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Validates container boundaries, inflation integrity, and resource limits.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class ZpmcContainerReaderTests
{
    /// <summary>Checks full inflated bytes against independently computed Python zlib hashes.</summary>
    /// <param name="label">The fixture label.</param>
    /// <param name="payloadHash">SHA-256 of the Python-inflated payload, recorded on 3 December 2026.</param>
    [TestMethod]
    [DataRow("eu-talv-example", "05990171210f5501c7929560ad235f17bada420de93917f76b4c134d75daf60c")]
    [DataRow("us-commanders", "65db12d6abf53bc7cb638a0c01609893f3311fbfcea3eff7ef94e144d79e67b4")]
    [DataRow("eu-commanders", "cd145c44ff7cbef6769bf18f6379e4179dedb5bd7a78d7fac8910f8ee4709c1b")]
    [DataRow("eu-pax-11256", "72d2c84b618fb49525cc648074788d40d37226668879865e2cb0cc8844c51b29")]
    [DataRow("eu-pax-11257", "8aaeb650ee572cf91d4d539f66d947e6d35854569ec921ddd3791ef8bee7cd6b")]
    public void ReadsFixture(string label, string payloadHash)
    {
        JsonElement fixture = FixtureFiles.Input(label);
        byte[] container = FixtureFiles.ReadBytes(FixtureFiles.RequiredString(fixture, "file"));
        byte[] payload = ZpmcContainerReader.Read(container);

        Assert.AreEqual(FixtureFiles.Reference(label).GetProperty("inflatedBytes").GetInt32(), payload.Length);
        Assert.AreEqual(payloadHash, Convert.ToHexStringLower(SHA256.HashData(payload)));
    }

    /// <summary>Supports empty, small, and multi-buffer payloads at exact limits.</summary>
    /// <param name="length">The payload length.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(257)]
    [DataRow(32768)]
    [DataRow(100000)]
    public void ReadsSyntheticPayloadAtExactLimits(int length)
    {
        byte[] payload = CreatePayload(length);
        byte[] container = CreateContainer(payload);

        CollectionAssert.AreEqual(payload, ZpmcContainerReader.Read(container, container.Length, payload.Length));
    }

    /// <summary>Reads only the provided memory slice and does not change caller bytes.</summary>
    [TestMethod]
    public void ReadsMemorySlice()
    {
        byte[] payload = "bounded memory"u8.ToArray();
        byte[] container = CreateContainer(payload);
        byte[] surrounded = new byte[container.Length + 14];
        container.CopyTo(surrounded, 7);

        CollectionAssert.AreEqual(payload, ZpmcContainerReader.Read(surrounded.AsMemory(7, container.Length)));
        CollectionAssert.AreEqual(container, surrounded.AsSpan(7, container.Length).ToArray());
    }

    /// <summary>Rejects every strict prefix, including missing checksum bytes after complete output.</summary>
    /// <param name="length">The original payload length.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(128)]
    public void RejectsEveryTruncatedPrefix(int length)
    {
        byte[] payload = CreatePayload(length);
        byte[] container = CreateContainer(payload);
        for (int prefix = 0; prefix < container.Length; prefix++)
        {
            int truncatedLength = prefix;
            Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container.AsMemory(0, truncatedLength)),
                $"Accepted {prefix} of {container.Length} bytes.");
        }
    }

    /// <summary>Rejects incorrect magic and unsupported little-endian versions.</summary>
    /// <param name="offset">The header byte to change.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    public void RejectsInvalidHeader(int offset)
    {
        byte[] container = CreateContainer([1, 2, 3]);
        container[offset] ^= 1;
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container));
    }

    /// <summary>Rejects incorrect sizes, unsigned overflows, and impossible array allocations.</summary>
    /// <param name="declaredSize">The forged unsigned 64-bit size.</param>
    [TestMethod]
    [DataRow(0UL)]
    [DataRow(2UL)]
    [DataRow(4UL)]
    [DataRow(2147483647UL)]
    [DataRow(4294967296UL)]
    [DataRow(ulong.MaxValue)]
    public void RejectsIncorrectDeclaredSize(ulong declaredSize)
    {
        byte[] container = CreateContainer([1, 2, 3]);
        BinaryPrimitives.WriteUInt64LittleEndian(container.AsSpan(8), declaredSize);
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container, maxPayloadBytes: int.MaxValue));
    }

    /// <summary>Rejects bad zlib headers, reserved deflate blocks, and corrupt Adler-32 checksums.</summary>
    /// <param name="part">The part of the compressed stream to corrupt.</param>
    [TestMethod]
    [DataRow("header")]
    [DataRow("block")]
    [DataRow("checksum")]
    [DataRow("dictionary")]
    public void RejectsCorruptCompression(string part)
    {
        byte[] container = CreateContainer([1, 2, 3]);
        switch (part)
        {
            case "header":
                container[16] = 0;
                break;
            case "block":
                container[18] = 7; // BFINAL=1, reserved BTYPE=3.
                break;
            case "checksum":
                container[^1] ^= 1;
                break;
            case "dictionary":
                container[16] = 0x78;
                container[17] = 0x20; // Valid FCHECK, but unsupported preset dictionary.
                break;
        }

        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container));
    }

    /// <summary>Rejects trailing bytes even when the decompressor could buffer them.</summary>
    /// <param name="trailingLength">The appended byte count.</param>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(8192)]
    [DataRow(16384)]
    public void RejectsTrailingBytes(int trailingLength)
    {
        byte[] container = CreateContainer([1, 2, 3]);
        Array.Resize(ref container, container.Length + trailingLength);
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container));
    }

    /// <summary>Rejects concatenated valid zlib members.</summary>
    [TestMethod]
    public void RejectsConcatenatedStreams()
    {
        byte[] container = CreateContainer([1, 2, 3]);
        byte[] concatenated = [.. container, .. container.AsSpan(16)];
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(concatenated));
    }

    /// <summary>Checks both resource limits before inflation.</summary>
    [TestMethod]
    public void RejectsResourceLimitViolations()
    {
        byte[] container = CreateContainer([1, 2, 3]);
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container, maxContainerBytes: container.Length - 1));
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container, maxPayloadBytes: 2));

        BinaryPrimitives.WriteUInt64LittleEndian(container.AsSpan(8), (ulong)ZpmcContainerReader.DefaultMaxPayloadBytes + 1);
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container));
    }

    /// <summary>Stops highly compressible output after the declared length plus a one-byte probe.</summary>
    [TestMethod]
    public void RejectsExpansionBeyondDeclaredSize()
    {
        byte[] container = CreateContainer(new byte[1024 * 1024]);
        BinaryPrimitives.WriteUInt64LittleEndian(container.AsSpan(8), 1);
        Assert.ThrowsExactly<InvalidDataException>(() => ZpmcContainerReader.Read(container, maxPayloadBytes: 1));
    }

    /// <summary>Distinguishes invalid caller limits from malformed input.</summary>
    [TestMethod]
    public void RejectsInvalidLimitArguments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ZpmcContainerReader.Read(ReadOnlyMemory<byte>.Empty, maxContainerBytes: 15));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ZpmcContainerReader.Read(ReadOnlyMemory<byte>.Empty, maxPayloadBytes: -1));
    }

    [SuppressMessage("Security", "CA5394:Do not use insecure randomness",
        Justification = "A fixed seed produces reproducible, incompressible test payloads; no security decisions use these bytes.")]
    private static byte[] CreatePayload(int length)
    {
        byte[] payload = new byte[length];
        new Random(1729).NextBytes(payload);
        return payload;
    }

    private static byte[] CreateContainer(ReadOnlySpan<byte> payload)
    {
        using MemoryStream stream = new();
        Span<byte> header = stackalloc byte[16];
        "ZpmC"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], 0);
        BinaryPrimitives.WriteUInt64LittleEndian(header[8..], (ulong)payload.Length);
        stream.Write(header);
        if (payload.IsEmpty)
        {
            // .NET 10's compressor emits no member for empty input. This is the
            // canonical empty zlib member (empty final block, Adler-32 = 1).
            stream.Write([0x78, 0x9c, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]);
            return stream.ToArray();
        }

        using (ZLibStream compressor = new(stream, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(payload);
        }

        return stream.ToArray();
    }
}

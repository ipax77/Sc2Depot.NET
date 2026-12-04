using System.Security.Cryptography;

namespace Sc2Depot.Cli;

internal sealed class S2qlDirectory(string directory)
{
    private const int MaximumBytes = 16 * 1024 * 1024;
    private readonly Dictionary<string, S2qlStringTable?> tables = new(StringComparer.Ordinal);

    internal S2qlStringTable? Resolve(SummaryStringFile file)
    {
        string sha = file.Sha256!;
        if (tables.TryGetValue(sha, out S2qlStringTable? cached))
        {
            return cached;
        }

        byte[] bytes;
        try
        {
            using FileStream source = File.OpenRead(Path.Combine(directory, sha + ".s2ql"));
            long length = source.Length;
            if (length > MaximumBytes)
            {
                throw new InvalidDataException("S2QL input exceeds the 16 MiB byte limit.");
            }

            bytes = new byte[(int)length];
            source.ReadExactly(bytes);
            if (source.ReadByte() != -1)
            {
                throw new InvalidDataException("S2QL input changed while reading.");
            }
        }
        catch (FileNotFoundException)
        {
            tables.Add(sha, null);
            return null;
        }

        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != sha)
        {
            throw new InvalidDataException($"S2QL SHA-256 mismatch: {sha}.");
        }

        using MemoryStream stream = new(bytes);
        S2qlStringTable table = S2qlStringTable.Parse(stream);
        tables.Add(sha, table);
        return table;
    }
}

using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>Immutable S2MI decoding settings; resource limits apply independently of schema bounds.</summary>
public sealed record MapInfoParseOptions
{
    /// <summary>Gets the maximum plain-BSN file size (default 16 MiB; nonnegative).</summary>
    public int MaxInputBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>Gets the maximum nesting depth, with the root at depth zero (default 64; range 0–128).</summary>
    public int MaxDepth { get; init; } = 64;

    /// <summary>Gets the cumulative budget for nodes and missing-field records (default 1,000,000; positive).</summary>
    public int MaxNodes { get; init; } = 1_000_000;

    /// <summary>Gets the maximum elements/fields per collection, including absent fields (default 1,000,000; nonnegative).</summary>
    public int MaxCollectionLength { get; init; } = 1_000_000;

    /// <summary>Gets the maximum bytes per blob, string, or bit-array storage (default 16 MiB; nonnegative).</summary>
    public int MaxBlobBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>Gets the maximum encoded bytes per variable integer (default 10; range 1–128).</summary>
    public int MaxVarintBytes { get; init; } = 10;

    /// <summary>Gets whether to enforce pinned schema bounds and string validity (default false).</summary>
    public bool StrictSchemaBounds { get; init; }

    /// <summary>Gets whether to accept and retain exactly one uninterpreted trailing byte from legacy artifacts (default false).</summary>
    public bool AllowLegacyTrailingByte { get; init; }

    internal BsnDecoderLimits CreateLimits()
    {
        BsnDecoderLimits limits = new()
        {
            MaxInputBytes = MaxInputBytes,
            MaxDepth = MaxDepth,
            MaxNodes = MaxNodes,
            MaxCollectionLength = MaxCollectionLength,
            MaxBlobBytes = MaxBlobBytes,
            MaxVarintBytes = MaxVarintBytes,
        };
        limits.Validate();
        return limits;
    }
}

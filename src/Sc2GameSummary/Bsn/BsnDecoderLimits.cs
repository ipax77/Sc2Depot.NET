namespace Sc2GameSummary.Bsn;

internal sealed record BsnDecoderLimits
{
    internal int MaxInputBytes { get; init; } = 16 * 1024 * 1024;

    internal int MaxDepth { get; init; } = 64;

    internal int MaxNodes { get; init; } = 1_000_000;

    internal int MaxCollectionLength { get; init; } = 1_000_000;

    internal int MaxBlobBytes { get; init; } = 16 * 1024 * 1024;

    internal int MaxVarintBytes { get; init; } = 10;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxInputBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxDepth, 128);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxNodes);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxCollectionLength);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxBlobBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxVarintBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxVarintBytes, 128);
    }
}

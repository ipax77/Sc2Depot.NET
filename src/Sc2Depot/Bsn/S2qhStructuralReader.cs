namespace Sc2Depot.Bsn;

// Borrow the payload. Public entry points supply an owned copy/buffer.
internal static class S2qhStructuralReader
{
    internal static BsnNode ReadPayload(ReadOnlyMemory<byte> payload,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false)
    {
        BsnSchema schema = BsnSchema.LoadPinned("Battlenet_Client");
        BsnDecoder decoder = new(schema, payload, limits, strictSchemaBounds);
        BsnNode root = decoder.ReadValue(schema.TypeId("Battlenet::MatchMaker::Header"));
        if (decoder.Position != payload.Length)
        {
            throw new InvalidDataException($"S2QH has trailing bytes after its single root at offset {decoder.Position}.");
        }

        return root;
    }
}

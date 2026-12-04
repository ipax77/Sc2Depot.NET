namespace Sc2Depot.Bsn;

// Borrow the payload. Public entry points supply an owned copy/buffer.
internal static class S2mhStructuralReader
{
    internal static BsnNode ReadPayload(ReadOnlyMemory<byte> payload,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false)
    {
        BsnSchema schema = BsnSchema.LoadPinned("Battlenet");
        BsnDecoder decoder = new(schema, payload, limits, strictSchemaBounds);
        BsnNode root = decoder.ReadValue(schema.TypeId("Battlenet::S2Map::Header"));
        if (decoder.Position != payload.Length)
        {
            throw new InvalidDataException($"S2MH has trailing bytes after its single root at offset {decoder.Position}.");
        }

        return root;
    }
}

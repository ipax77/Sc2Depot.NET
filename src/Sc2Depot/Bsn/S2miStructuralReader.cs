namespace Sc2Depot.Bsn;

// Borrow the payload. Public entry points supply an owned copy/buffer.
internal static class S2miStructuralReader
{
    internal static BsnNode ReadPayload(ReadOnlyMemory<byte> payload,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false, bool allowLegacyTrailingByte = false)
    {
        BsnSchema schema = BsnSchema.LoadPinned("Battlenet_Client");
        BsnDecoder decoder = new(schema, payload, limits, strictSchemaBounds);
        BsnNode root = decoder.ReadValue(schema.TypeId("Battlenet::S2Map::Info"));
        if (decoder.Position != payload.Length && !(allowLegacyTrailingByte && payload.Length - decoder.Position == 1))
        {
            throw new InvalidDataException($"S2MI has trailing bytes after its single root at offset {decoder.Position}.");
        }

        return root;
    }
}

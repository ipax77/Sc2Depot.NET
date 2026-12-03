using Sc2GameSummary.Containers;

namespace Sc2GameSummary.Bsn;

// Read owns the inflated payload; ReadPayload borrows the caller's memory.
// All nodes retain slices of that payload, including unknown fields.
internal sealed record S2gsStructure(ReadOnlyMemory<byte> Payload, BsnNode[] Roots, int ConsumedBytes);

internal static class S2gsStructuralReader
{
    internal static S2gsStructure Read(ReadOnlyMemory<byte> container,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false,
        int maxContainerBytes = 16 * 1024 * 1024)
    {
        limits ??= new();
        limits.Validate();
        byte[] payload = ZpmcContainerReader.Read(container, maxContainerBytes, limits.MaxInputBytes);
        return ReadPayload(payload, limits, strictSchemaBounds);
    }

    internal static S2gsStructure ReadPayload(ReadOnlyMemory<byte> payload,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false)
    {
        BsnSchema schema = BsnSchema.LoadPinned();
        BsnDecoder decoder = new(schema, payload, limits, strictSchemaBounds);
        // Resolve names in the selected catalog, never borrow numeric IDs from
        // another schema representation. One decoder shares limits across roots.
        List<BsnNode> roots =
        [
            decoder.ReadValue(schema.TypeId("Battlenet::S2Game::Summary::Data")),
            decoder.ReadValue(schema.TypeId("Battlenet::Result::DefinitionListContainer")),
            decoder.ReadValue(schema.TypeId("Battlenet::Result::PlayerListContainer")),
        ];
        int instanceType = schema.TypeId("Battlenet::Result::InstanceListContainer");
        while (decoder.Position < payload.Length)
        {
            roots.Add(decoder.ReadValue(instanceType));
        }

        return new(payload, roots.ToArray(), decoder.Position);
    }
}

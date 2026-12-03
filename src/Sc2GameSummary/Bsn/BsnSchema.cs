using System.Collections.Frozen;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Sc2GameSummary.Bsn;

internal sealed class BsnSchema
{
    private static readonly Lazy<BsnSchema> PinnedClient = new(() => LoadEmbedded("Battlenet_Client"));
    private static readonly Lazy<BsnSchema> PinnedBase = new(() => LoadEmbedded("Battlenet"));
    private readonly FrozenDictionary<int, BsnType> types;
    private readonly FrozenDictionary<int, BsnType> resolvedTypes;
    private readonly FrozenDictionary<string, int> names;

    private BsnSchema(int build, string catalog, Dictionary<int, BsnType> definitions)
    {
        Build = build;
        Catalog = catalog;
        types = definitions.ToFrozenDictionary();
        Dictionary<string, int> byName = new(StringComparer.Ordinal);
        Dictionary<int, BsnType> resolved = [];
        foreach (BsnType type in types.Values)
        {
            if (type.Name is not null)
            {
                byName.TryAdd(type.Name, type.Id);
            }

            if (type.InnerTypeId is int inner && !types.ContainsKey(inner))
            {
                throw new InvalidDataException($"Schema type {type.Id} references missing type {inner}.");
            }

            foreach (BsnMember member in type.Members.Values)
            {
                if (!types.ContainsKey(member.TypeId))
                {
                    throw new InvalidDataException($"Schema member {member.Name} references missing type {member.TypeId}.");
                }
            }

            BsnType concrete = type;
            HashSet<int> seen = [];
            while (concrete.Kind == BsnKind.DynArray)
            {
                if (!seen.Add(concrete.Id))
                {
                    throw new InvalidDataException($"Cyclic schema indirection at type {concrete.Id}.");
                }

                concrete = types[concrete.InnerTypeId!.Value];
            }

            resolved.Add(type.Id, concrete);
        }

        resolvedTypes = resolved.ToFrozenDictionary();
        names = byName.ToFrozenDictionary(StringComparer.Ordinal);
    }

    internal int Build { get; }

    internal string Catalog { get; }

    internal int TypeCount => types.Count;

    internal static BsnSchema LoadPinned(string catalog = "Battlenet_Client") => catalog switch
    {
        "Battlenet_Client" => PinnedClient.Value,
        "Battlenet" => PinnedBase.Value,
        _ => throw new ArgumentException("The pinned bundle does not contain this catalog.", nameof(catalog)),
    };

    internal int TypeId(string name) => names.TryGetValue(name, out int id)
        ? id : throw new ArgumentException($"Unknown schema type name '{name}'.", nameof(name));

    internal BsnType Resolve(int typeId) => resolvedTypes.TryGetValue(typeId, out BsnType? type)
        ? type : throw new ArgumentOutOfRangeException(nameof(typeId), typeId, "Unknown schema type ID.");

    // Schema definitions are trusted configuration, not part of the untrusted BSN
    // input. Limits on decoder work are applied separately by BsnDecoderLimits.
    internal static BsnSchema Load(ReadOnlyMemory<byte> json, string catalog)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            int build = root.GetProperty("build").GetInt32();
            Dictionary<int, BsnType> definitions = [];
            foreach (JsonElement definition in root.GetProperty("catalogs").GetProperty(catalog).GetProperty("types").EnumerateArray())
            {
                BsnType type = ReadType(definition);
                definitions.Add(type.Id, type);
            }

            return new BsnSchema(build, catalog, definitions);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException
            or InvalidOperationException or FormatException or ArgumentException or OverflowException)
        {
            throw new InvalidDataException("Invalid BSN schema bundle or catalog.", exception);
        }
    }

    private static BsnSchema LoadEmbedded(string catalog)
    {
        using Stream stream = typeof(BsnSchema).Assembly.GetManifestResourceStream("Sc2GameSummary.Schema96921.json")
            ?? throw new InvalidOperationException("The pinned BSN schema resource is missing.");
        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return Load(buffer.ToArray(), catalog);
    }

    private static BsnType ReadType(JsonElement definition)
    {
        string kindName = RequiredString(definition, "kind");
        if (!Enum.TryParse(kindName, out BsnKind kind) || !Enum.IsDefined(kind)
            || !string.Equals(kindName, kind.ToString(), StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unsupported schema kind '{kindName}'.");
        }

        int? inner = kind switch
        {
            BsnKind.Array => definition.GetProperty("elementTypeId").GetInt32(),
            BsnKind.Optional or BsnKind.DynArray => definition.GetProperty("innerTypeId").GetInt32(),
            _ => null,
        };
        BsnBounds? bounds = null;
        if (definition.TryGetProperty("bounds", out JsonElement range))
        {
            bool lengthRange = range.TryGetProperty("lower", out _);
            bounds = new(ReadInteger(range.GetProperty(lengthRange ? "lower" : "base")),
                ReadInteger(range.GetProperty(lengthRange ? "upper" : "bound")));
            if (bounds.Minimum > bounds.Maximum)
            {
                throw new InvalidDataException("Schema bounds are reversed.");
            }
        }

        Dictionary<BigInteger, BsnMember> members = [];
        HashSet<string> memberNames = new(StringComparer.Ordinal);
        if (kind is BsnKind.Struct or BsnKind.Choice)
        {
            string property = kind == BsnKind.Struct ? "fields" : "variants";
            if (definition.TryGetProperty(property, out JsonElement entries))
            {
                foreach (JsonElement entry in entries.EnumerateArray())
                {
                    BigInteger tag = ReadInteger(entry.GetProperty(kind == BsnKind.Struct ? "tag" : "tagValue"));
                    string memberName = RequiredString(entry, "name");
                    if (!memberNames.Add(memberName))
                    {
                        throw new InvalidDataException($"Duplicate schema member name '{memberName}'.");
                    }

                    members.Add(tag, new(tag, memberName, entry.GetProperty("typeId").GetInt32()));
                }
            }
        }

        Dictionary<BigInteger, string> enumNames = [];
        if (definition.TryGetProperty("enumValues", out JsonElement values))
        {
            int index = 0;
            foreach (JsonElement value in values.EnumerateArray())
            {
                BigInteger number = value.TryGetProperty("value", out JsonElement explicitValue) ? ReadInteger(explicitValue) : index;
                enumNames.TryAdd(number, RequiredString(value, "name"));
                index++;
            }
        }

        string? name = definition.TryGetProperty("name", out JsonElement typeName) ? typeName.GetString() : null;
        return new(definition.GetProperty("typeId").GetInt32(), name, kind, inner, bounds,
            members.ToFrozenDictionary(), enumNames.ToFrozenDictionary());
    }

    private static BigInteger ReadInteger(JsonElement value) =>
        BigInteger.Parse(value.GetRawText(), CultureInfo.InvariantCulture);

    private static string RequiredString(JsonElement value, string name) =>
        value.GetProperty(name).GetString() ?? throw new InvalidDataException($"Schema property '{name}' is null.");
}

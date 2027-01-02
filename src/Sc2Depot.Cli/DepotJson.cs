using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Sc2Depot.Cli;

internal static class DepotJson
{
    private static readonly JsonSerializerOptions[] Formats =
    [
        CreateOptions(false, false), CreateOptions(false, true),
        CreateOptions(true, false), CreateOptions(true, true),
    ];

    internal static string Serialize(GameSummary summary, bool includeRaw, bool compact) =>
        JsonSerializer.Serialize(new { FormatVersion = 1, Summary = summary }, Formats[(includeRaw ? 2 : 0) + (compact ? 1 : 0)]);

    internal static string Serialize(MapHeader header, bool includeRaw, bool compact) =>
        JsonSerializer.Serialize(new { FormatVersion = 1, MapHeader = header }, Formats[(includeRaw ? 2 : 0) + (compact ? 1 : 0)]);

    internal static string Serialize(MapInfo info, bool includeRaw, bool compact) =>
        JsonSerializer.Serialize(new { FormatVersion = 1, MapInfo = info }, Formats[(includeRaw ? 2 : 0) + (compact ? 1 : 0)]);

    internal static string Serialize(MatchmakerHeader header, bool includeRaw, bool compact) =>
        JsonSerializer.Serialize(new { FormatVersion = 1, MatchmakerHeader = header }, Formats[(includeRaw ? 2 : 0) + (compact ? 1 : 0)]);

    internal static string Serialize(MatchmakerHeader header, MatchmakerHeaderStrings strings, bool includeRaw, bool compact) =>
        JsonSerializer.Serialize(new { FormatVersion = 1, MatchmakerHeader = header, LocalizedStrings = strings },
            Formats[(includeRaw ? 2 : 0) + (compact ? 1 : 0)]);

    private static JsonSerializerOptions CreateOptions(bool includeRaw, bool compact)
    {
        DefaultJsonTypeInfoResolver resolver = new();
        resolver.Modifiers.Add(typeInfo =>
        {
            // Typed projections share raw nodes and the statistics index repeats data.
            // Export each projection once, with complete raw roots available on request.
            for (int index = typeInfo.Properties.Count - 1; index >= 0; index--)
            {
                string name = typeInfo.Properties[index].Name;
                if ((name == "raw" && !((typeInfo.Type == typeof(MapHeader) || typeInfo.Type == typeof(MapInfo) || typeInfo.Type == typeof(MatchmakerHeader)) && includeRaw))
                    || (typeInfo.Type == typeof(MapInfo) && name == "inputBytes" && !includeRaw)
                    || (typeInfo.Type == typeof(SummaryStatistics) && name == "byKey")
                    // Lobby attributes are an opt-in library view. Preserve the formatVersion 1 export.
                    || (typeInfo.Type == typeof(GameSummary) && name == "lobbyAttributes")
                    || (typeInfo.Type == typeof(GameSummary) && name == "roots" && !includeRaw))
                {
                    typeInfo.Properties.RemoveAt(index);
                }
            }
        });
        JsonSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = !compact,
            TypeInfoResolver = resolver,
            // Raw nodes add JSON wrappers to the parser's maximum 64 levels.
            MaxDepth = 512,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };
        options.Converters.Add(new BigIntegerConverter());
        options.Converters.Add(new FourCCConverter());
        return options;
    }

    private sealed class BigIntegerConverter : JsonConverter<BigInteger>
    {
        public override BigInteger Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, BigInteger value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }

    private sealed class FourCCConverter : JsonConverter<FourCC>
    {
        public override FourCC Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, FourCC value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}

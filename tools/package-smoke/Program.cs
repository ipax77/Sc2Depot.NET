using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Sc2Depot;

if (args.Length != 3)
{
    throw new ArgumentException("Expected fixture directory, schema hash, and schema-license hash.");
}

string fixtures = Path.GetFullPath(args[0]);
Assembly assembly = typeof(GameSummary).Assembly;
Require(assembly.GetExportedTypes().All(type => type.Namespace == "Sc2Depot"), "Unexpected public implementation namespace.");
string[] resources = assembly.GetManifestResourceNames();
Require(resources.Length == 2, "Unexpected embedded resource inventory.");
CheckResource("Sc2Depot.Schema96921.json", args[1]);
CheckResource("Sc2Depot.SchemaLicense.txt", args[2]);

using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixtures, "manifest.json")));
int summaries = 0;
foreach (JsonElement entry in manifest.RootElement.GetProperty("samples").EnumerateArray())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(fixtures, entry.GetProperty("file").GetString()!));
    GameSummary result = GameSummaryParser.Parse(bytes);
    Require(result.Roots.Count == 15 && result.Statistics.Definitions.Count == 643, "Direct Strike parsing failed.");
    LobbyAttributeInstance slot = result.LobbyAttributes.Instances.First(item => item.Variant?.Name == "slot");
    Require(slot.Key is LobbyAttributeKey key && result.LobbyAttributes.FindInstance(key) == slot,
        "Packaged lobby lookup failed.");
    SummaryPlayer participant = result.Players.First(player => player.Role?.Name == "Participant");
    Require(slot.ForPlayer(participant)?.Code is not null, "Packaged lobby selection failed.");
    using MemoryStream stream = new(bytes);
    Require(GameSummaryParser.Parse(stream).ConsumedBytes == result.ConsumedBytes && stream.CanRead, "Stream API/ownership failed.");
    summaries++;
}

string realDirectory = Path.Combine(fixtures, "build-order");
using JsonDocument realManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(realDirectory, "manifest.json")));
GameSummary coop = GameSummaryParser.Parse(File.ReadAllBytes(Path.Combine(realDirectory, realManifest.RootElement.GetProperty("file").GetString()!)));
Dictionary<string, S2mlStringTable> tables = [];
foreach (JsonElement entry in realManifest.RootElement.GetProperty("stringFiles").EnumerateArray())
{
    using FileStream stream = File.OpenRead(Path.Combine(realDirectory, entry.GetProperty("file").GetString()!));
    tables.Add(entry.GetProperty("sha256").GetString()!, S2mlStringTable.Parse(stream));
    Require(stream.CanRead, "S2ML stream was closed.");
}

SummaryStringReference mapReference = coop.MapNameReference ?? throw new InvalidDataException("Missing map reference.");
SummaryLocalizedString title = coop.Localization.Resolve(mapReference, [new(0x656E5553)], file => tables.GetValueOrDefault(file.Sha256!));
Require(title.Text == "Oblivion Express", "Packaged localization failed.");
SummaryStatisticViews views = coop.Statistics.CreateViews();
Require(views.BuildOrders.Count == 2 && views.BuildOrders.Sum(build => build.Entries.Count) == 128, "Packaged build-order views failed.");
Require(views.BuildOrders[0].OrderedEntries[0].WholeGameSeconds == 11, "Packaged build-order clock failed.");
summaries++;

string historicalDirectory = Path.Combine(fixtures, "release-readiness");
using JsonDocument historicalManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(historicalDirectory, "manifest.json")));
GameSummary historical = GameSummaryParser.Parse(File.ReadAllBytes(Path.Combine(historicalDirectory, historicalManifest.RootElement.GetProperty("file").GetString()!)));
Require(historical.Roots.Count == 9 && historical.Players.Count(player => player.Role?.Name == "Watcher") == 6, "Packaged historical/observer parsing failed.");
SummaryStatisticViews historicalViews = historical.Statistics.CreateViews();
Require(historicalViews.BuildOrders.Select(build => build.Slot).SequenceEqual([10, 11]), "Historical slots were renumbered.");
Require(historicalViews.BuildOrders.All(build => build.Entries.Count == 64), "Historical repeated instances were lost.");
summaries++;

try
{
    _ = GameSummaryParser.Parse(new byte[] { 0 });
    throw new InvalidOperationException("Malformed data was accepted.");
}
catch (InvalidDataException)
{
    // The documented package error contract is observable by an ordinary consumer.
}

string mapDirectory = Path.Combine(fixtures, "map-headers");
using JsonDocument mapManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory, "manifest.json")));
int headers = 0;
foreach (JsonElement entry in mapManifest.RootElement.GetProperty("samples").EnumerateArray())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(mapDirectory, entry.GetProperty("file").GetString()!));
    MapHeader result = MapHeaderParser.Parse(bytes, new() { MaxInputBytes = bytes.Length });
    JsonElement observed = entry.GetProperty("observed");
    Require(result.ConsumedBytes == bytes.Length && result.Raw.WireBytes.Span.SequenceEqual(bytes), "Packaged map-header consumption failed.");
    Require(result.Id == observed.GetProperty("mapId").GetInt64()
        && result.Version == observed.GetProperty("rawVersion").GetInt64()
        && result.FileName == observed.GetProperty("filename").GetString()
        && result.ResultDefinitions.Count == observed.GetProperty("resultDefinitionCount").GetInt32(), "Packaged map metadata failed.");
    Require(result.ArchiveHandle?.Usage == new FourCC(0x73326D61), "Packaged archive handle failed.");
    using MemoryStream stream = new(bytes);
    Require(MapHeaderParser.Parse(stream).ConsumedBytes == result.ConsumedBytes && stream.CanRead, "Map-header stream API/ownership failed.");
    headers++;
}

Require(headers == 4, "Missing packaged-consumer map-header cases.");
string infoDirectory = Path.Combine(fixtures, "map-info");
using JsonDocument infoManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(infoDirectory, "manifest.json")));
int informationFiles = 0;
foreach (JsonElement entry in infoManifest.RootElement.GetProperty("samples").EnumerateArray())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(infoDirectory, entry.GetProperty("file").GetString()!));
    MapInfoParseOptions options = new() { AllowLegacyTrailingByte = true, MaxInputBytes = bytes.Length };
    MapInfo info = MapInfoParser.Parse(bytes, options);
    JsonElement observed = entry.GetProperty("observed");
    Require(info.InputBytes.Span.SequenceEqual(bytes)
        && Convert.ToHexStringLower(info.TrailingBytes.Span) == entry.GetProperty("trailingHex").GetString(), "Packaged S2MI byte preservation failed.");
    Require(info.Id == observed.GetProperty("mapId").GetInt64()
        && info.Version == observed.GetProperty("rawVersion").GetInt64()
        && info.Name == observed.GetProperty("name").GetString(), "Packaged S2MI metadata failed.");
    Require(info.HeaderHandle?.Usage == new FourCC(0x73326D68), "Packaged S2MI header handle failed.");
    using MemoryStream stream = new(bytes);
    Require(MapInfoParser.Parse(stream, options).ConsumedBytes == info.ConsumedBytes && stream.CanRead, "S2MI stream API/ownership failed.");
    if (!info.TrailingBytes.IsEmpty)
    {
        try
        {
            _ = MapInfoParser.Parse(bytes);
            throw new InvalidOperationException("S2MI suffix was accepted without opt-in.");
        }
        catch (InvalidDataException)
        {
            // Legacy byte acceptance must remain an explicit caller choice.
        }
    }

    informationFiles++;
}

Require(informationFiles == 4, "Missing packaged-consumer S2MI cases.");
string queueDirectory = Path.Combine(fixtures, "matchmaker-headers");
using JsonDocument queueManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(queueDirectory, "manifest.json")));
int queues = 0;
foreach (JsonElement entry in queueManifest.RootElement.GetProperty("samples").EnumerateArray())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(queueDirectory, entry.GetProperty("file").GetString()!));
    MatchmakerHeader header = MatchmakerHeaderParser.Parse(bytes, new() { MaxInputBytes = bytes.Length });
    JsonElement observed = entry.GetProperty("observed");
    Require(header.ConsumedBytes == bytes.Length && header.Raw.WireBytes.Span.SequenceEqual(bytes), "Packaged S2QH byte preservation failed.");
    Require(header.Id == observed.GetProperty("handle").GetProperty("m_id").GetInt64()
        && header.Version == observed.GetProperty("handle").GetProperty("m_version").GetInt64()
        && header.Maps.Count == observed.GetProperty("mapCount").GetInt32(), "Packaged S2QH metadata failed.");
    using MemoryStream stream = new(bytes);
    Require(MatchmakerHeaderParser.Parse(stream).ConsumedBytes == header.ConsumedBytes && stream.CanRead, "S2QH stream API/ownership failed.");
    queues++;
}

Require(queues == 4, "Missing packaged-consumer S2QH cases.");
string localizationDirectory = Path.Combine(fixtures, "matchmaker-localization");
using JsonDocument localizationManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(localizationDirectory, "manifest.json")));
using JsonDocument localizationExpected = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(localizationDirectory, "expected.json")));
int localizedQueues = 0;
foreach (JsonElement entry in localizationManifest.RootElement.GetProperty("files").EnumerateArray())
{
    string sha = entry.GetProperty("sha256").GetString()!;
    byte[] data = File.ReadAllBytes(Path.Combine(localizationDirectory, sha + ".s2ql"));
    Require(Convert.ToHexStringLower(SHA256.HashData(data)) == sha, "S2QL fixture hash mismatch.");
    using MemoryStream stream = new(data);
    S2qlStringTable table = S2qlStringTable.Parse(stream);
    Require(stream.CanRead && table.Locale == entry.GetProperty("locale").GetString(), "S2QL locale/ownership failed.");
    MatchmakerHeader header = MatchmakerHeaderParser.Parse(File.ReadAllBytes(Path.Combine(queueDirectory, entry.GetProperty("header").GetString()!)));
    FourCC locale = header.Localization.Locales[entry.GetProperty("localeIndex").GetInt32()].Code!.Value;
    MatchmakerHeaderStrings strings = header.ResolveStrings([locale], file => file.Sha256 == sha ? table : null);
    JsonElement expected = localizationExpected.RootElement.GetProperty(sha);
    Require(strings.Name?.Text == expected.GetProperty("0").GetString()
        && strings.ShortName?.Text == expected.GetProperty("1").GetString()
        && strings.Description?.Text == expected.GetProperty("2").GetString(), "Packaged S2QL resolution failed.");
    Require(strings.Name?.File?.Sha256 == sha && strings.Name?.Locale?.Code == locale, "S2QL provenance failed.");
    localizedQueues++;
}

Require(localizedQueues == 8, "Missing packaged-consumer S2QL cases.");
Console.WriteLine($"Packed S2QL consumer passed: {localizedQueues} real localized headers.");
Console.WriteLine($"Packed consumer passed: {summaries} real summaries, {headers} map headers, {informationFiles} map information files, {queues} matchmaker headers, six observer roles, 128 co-op and 128 historical build events, embedded schema/licenses, and stream ownership.");
Console.WriteLine($"Loaded package assembly: {assembly.Location}");

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidDataException(message);
    }
}

void CheckResource(string name, string expectedHash)
{
    using Stream stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing embedded resource: " + name);
    Require(Convert.ToHexStringLower(SHA256.HashData(stream)) == expectedHash, "Embedded content differs: " + name);
}

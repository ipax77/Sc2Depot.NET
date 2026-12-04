using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sc2Depot.Cli;
using Sc2Depot.Tests.Fixtures;
using static Sc2Depot.Tests.Fixtures.SummaryWireFixture;

namespace Sc2Depot.Tests;

/// <summary>Checks opt-in S2QL resolution, offline file selection and atomic CLI failures.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class MatchmakerLocalizationCliTests
{
    private static string TablesDirectory => Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-localization");

    /// <summary>Gets each preserved queue/locale in both file and raw-stdin export modes.</summary>
    public static IEnumerable<object[]> Samples => FixtureFiles.ReadJson("matchmaker-localization/manifest.json")
        .GetProperty("files").EnumerateArray().SelectMany(entry => new[]
        {
            new object[] { entry.GetProperty("sha256").GetString()!, false },
            new object[] { entry.GetProperty("sha256").GetString()!, true },
        });

    /// <summary>Exports exact localized text, original references and source provenance.</summary>
    /// <param name="sha">Localization hash.</param>
    /// <param name="raw">Use binary stdin and include the raw header.</param>
    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void ExportsRealStrings(string sha, bool raw)
    {
        JsonElement entry = FixtureFiles.ReadJson("matchmaker-localization/manifest.json").GetProperty("files")
            .EnumerateArray().Single(item => item.GetProperty("sha256").GetString() == sha);
        string path = Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-headers", entry.GetProperty("header").GetString()!);
        byte[] bytes = File.ReadAllBytes(path);
        string locale = entry.GetProperty("locale").GetString()!;
        string[] args = ["--s2ql-directory", TablesDirectory, "--locale", "zzZZ", "--locale", locale,
            .. raw ? new[] { "--raw", "--compact", "--format", "s2qh", "-" } : new[] { path }];
        using ChunkedReadStream input = new(bytes, 7);
        (int code, string output, string error) = Run(args, input);
        Assert.AreEqual(0, code, error);
        Assert.AreEqual(string.Empty, error);
        Assert.IsFalse(input.IsDisposed);
        Assert.AreEqual(raw ? bytes.Length : 0, input.BytesRead);
        using JsonDocument document = JsonDocument.Parse(output, new() { MaxDepth = 512 });
        JsonElement strings = document.RootElement.GetProperty("localizedStrings");
        JsonElement expected = FixtureFiles.ReadJson("matchmaker-localization/expected.json").GetProperty(sha);
        string[] names = ["name", "shortName", "description"];
        for (int index = 0; index < names.Length; index++)
        {
            JsonElement value = strings.GetProperty(names[index]);
            Assert.AreEqual(expected.GetProperty(index.ToString(CultureInfo.InvariantCulture)).GetString(), value.GetProperty("text").GetString());
            Assert.AreEqual(locale, value.GetProperty("locale").GetProperty("code").GetString());
            Assert.AreEqual(sha, value.GetProperty("file").GetProperty("sha256").GetString());
            Assert.AreEqual("0", value.GetProperty("reference").GetProperty("fileIndex").GetString());
            Assert.AreEqual(index.ToString(CultureInfo.InvariantCulture), value.GetProperty("reference").GetProperty("id").GetString());
        }

        JsonElement header = document.RootElement.GetProperty("matchmakerHeader");
        Assert.AreEqual(raw, header.TryGetProperty("raw", out JsonElement root));
        if (raw)
        {
            CollectionAssert.AreEqual(bytes, root.GetProperty("wireBytes").GetBytesFromBase64());
        }
    }

    /// <summary>Missing local files fall through in caller order and unresolved references remain explicit.</summary>
    [TestMethod]
    public void MissingFilesFallBackAndDefaultOutputIsUnchanged()
    {
        JsonElement entry = FixtureFiles.ReadJson("matchmaker-localization/manifest.json").GetProperty("files")
            .EnumerateArray().First(item => item.GetProperty("locale").GetString() == "enUS");
        string path = Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-headers", entry.GetProperty("header").GetString()!);
        WithDirectory(directory =>
        {
            (int code, string output, string error) = Run(["--s2ql-directory", directory, "--locale", "enUS", path], Stream.Null);
            Assert.AreEqual(0, code, error);
            using JsonDocument unresolved = JsonDocument.Parse(output);
            Assert.AreEqual(JsonValueKind.Null, unresolved.RootElement.GetProperty("localizedStrings").GetProperty("name").GetProperty("text").ValueKind);
            string filename = entry.GetProperty("sha256").GetString() + ".s2ql";
            File.Copy(Path.Combine(TablesDirectory, filename), Path.Combine(directory, filename));
            (code, output, error) = Run(["--s2ql-directory", directory, "--locale", "deDE", "--locale", "enUS", path], Stream.Null);
            Assert.AreEqual(0, code, error);
            using JsonDocument resolved = JsonDocument.Parse(output);
            Assert.AreEqual("enUS", resolved.RootElement.GetProperty("localizedStrings").GetProperty("name").GetProperty("locale").GetProperty("code").GetString());
        });
        (int defaultCode, string defaultOutput, string defaultError) = Run([path], Stream.Null);
        Assert.AreEqual(0, defaultCode, defaultError);
        Assert.AreEqual(DepotJson.Serialize(MatchmakerHeaderParser.Parse(File.ReadAllBytes(path)), false, false) + Environment.NewLine, defaultOutput);
        using JsonDocument original = JsonDocument.Parse(defaultOutput);
        Assert.IsFalse(original.RootElement.TryGetProperty("localizedStrings", out _));
    }

    /// <summary>Bad options fail before reading input or writing JSON.</summary>
    /// <param name="arguments">Invalid argument list.</param>
    [TestMethod]
    [DataRow(new[] { "--s2ql-directory" })]
    [DataRow(new[] { "--locale" })]
    [DataRow(new[] { "--locale", "english", "-" })]
    [DataRow(new[] { "--locale", "éééé", "-" })]
    [DataRow(new[] { "--locale", "../x", "-" })]
    [DataRow(new[] { "--locale", "enUS", "--format", "s2qh", "-" })]
    [DataRow(new[] { "--s2ql-directory", "x", "--format", "s2qh", "-" })]
    [DataRow(new[] { "--s2ql-directory", "x", "--locale", "enUS", "--format", "s2gs", "-" })]
    [DataRow(new[] { "--s2ql-directory", "x", "--s2ql-directory", "x", "--locale", "enUS", "-" })]
    public void InvalidOptionsFailBeforeReading(string[] arguments)
    {
        using ChunkedReadStream source = new([5, 0]);
        (int code, string output, string error) = Run(arguments, source);
        Assert.AreEqual(2, code);
        Assert.AreEqual(string.Empty, output);
        Assert.IsFalse(string.IsNullOrEmpty(error));
        Assert.AreEqual(0, source.BytesRead);
        Assert.IsFalse(source.IsDisposed);
    }

    /// <summary>Invalid XML, oversized files and hash mismatches fail atomically with source ownership preserved.</summary>
    /// <param name="failure">The invalid local input.</param>
    [TestMethod]
    [DataRow("xml")]
    [DataRow("hash")]
    [DataRow("size")]
    [DataRow("directory")]
    public void LocalFileFailuresProduceNoJson(string failure)
    {
        WithDirectory(directory =>
        {
            byte[] data = Encoding.UTF8.GetBytes(failure == "xml" ? "<locale><e" : "<locale/>");
            byte[] digest = SHA256.HashData(data);
            if (failure == "hash")
            {
                data = Encoding.UTF8.GetBytes("<locale locale='changed'/>");
            }

            string path = Path.Combine(directory, Convert.ToHexStringLower(digest) + ".s2ql");
            File.WriteAllBytes(path, data);
            if (failure == "size")
            {
                using FileStream large = File.OpenWrite(path);
                large.SetLength(16 * 1024 * 1024 + 1);
            }

            byte[] locale = Struct((0, [7, .. "enUS"u8]), (1, Array([2, 80, .. "s2ql"u8, 0, 0, 69, 85, .. digest])));
            byte[] header = Struct((0, Struct((2, Array(locale)), (4, Struct((1, Number(0)), (2, Number(0)))))));
            using ChunkedReadStream source = new(header);
            (int code, string output, string error) = Run(["--format", "s2qh", "--s2ql-directory",
                failure == "directory" ? Path.Combine(directory, "missing") : directory, "--locale", "enUS", "-"], source);
            Assert.AreEqual(1, code);
            Assert.AreEqual(string.Empty, output);
            Assert.IsFalse(string.IsNullOrEmpty(error));
            Assert.IsFalse(source.IsDisposed);
        });
    }

    private static (int Code, string Output, string Error) Run(string[] arguments, Stream source)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        int code = CliApplication.Run(arguments, source, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static void WithDirectory(Action<string> action)
    {
        string directory = Path.Combine(Path.GetTempPath(), "Sc2Depot-s2ql-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            action(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

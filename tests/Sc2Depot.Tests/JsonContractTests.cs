using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Nodes;
using Sc2Depot.Cli;
using Sc2Depot.Tests.Fixtures;

namespace Sc2Depot.Tests;

/// <summary>Locks formatVersion 1 to reviewed output, independently of the current model shape.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class JsonContractTests
{
    private static readonly string[] Names = ["summary", "statistics", "map-header", "map-info", "legacy-map-info", "matchmaker", "localized", "unresolved"];
    private static readonly bool[] Modes = [false, true];

    /// <summary>Gets each contract in ordinary/raw and compact/indented modes.</summary>
    public static IEnumerable<object[]> Cases =>
        from name in Names
        from raw in Modes
        from compact in Modes
        select new object[] { name, raw, compact };

    /// <summary>Checks every property, scalar kind/value, null, and array position against checked-in JSON.</summary>
    /// <param name="name">The documented input case.</param>
    /// <param name="raw">Whether complete raw data is included.</param>
    /// <param name="compact">Whether whitespace is omitted.</param>
    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void ExportMatchesReviewedContract(string name, bool raw, bool compact)
    {
        (byte[] bytes, string format, string[] options) = Input(name);
        string[] args = ["--format", format, .. options, .. raw ? new[] { "--raw" } : [],
            .. compact ? new[] { "--compact" } : [], "-"];
        using MemoryStream input = new(bytes);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(0, CliApplication.Run(args, input, output, error), error.ToString());
        Assert.AreEqual("", error.ToString());
        Assert.IsTrue(input.CanRead);

        string filename = name + (raw ? ".raw.json" : ".json");
        string baseline = Path.Combine(AppContext.BaseDirectory, "Contracts", filename);
        string actual = output.ToString();
        bool matches = File.Exists(baseline) && JsonNode.DeepEquals(
            JsonNode.Parse(File.ReadAllText(baseline), documentOptions: new() { MaxDepth = 512 }),
            JsonNode.Parse(actual, documentOptions: new() { MaxDepth = 512 }));
        if (!matches)
        {
            // Diagnostic output only. Tests never create or replace expected contracts.
            string directory = Path.Combine(AppContext.BaseDirectory, "ContractActual");
            Directory.CreateDirectory(directory);
            string candidate = Path.Combine(directory, name + (raw ? ".raw" : "") + (compact ? ".compact" : "") + ".json");
            File.WriteAllText(candidate, actual);
            Assert.Fail($"JSON contract changed or is missing: {baseline}. Review actual output at {candidate}; do not accept changes automatically.");
        }
    }

    private static (byte[] Bytes, string Format, string[] Options) Input(string name)
    {
        string tables = Path.Combine(FixtureFiles.DirectoryPath, "matchmaker-localization");
        return name switch
        {
            "summary" => (SummaryWireFixture.Container(SummaryWireFixture.Payload()), "s2gs", []),
            "statistics" => (StatisticsWireFixture.Create(), "s2gs", []),
            "map-header" => (FixtureFiles.ReadBytes("map-headers/b6e6d8419fe0fadc0591d120c07da73610ad766993342c2f6c7ebed670e2ccad.s2mh"), "s2mh", []),
            "map-info" => (FixtureFiles.ReadBytes("map-info/0004e8a9117988bd8691a6e990ddf68effab5fbd87f3b13124d5bb7c0971af2e.s2mi"), "s2mi", []),
            "legacy-map-info" => (FixtureFiles.ReadBytes("map-info/5c16721ecb9d432ac54e91356edb1cfa805d98f33a39115a1563e12a1cc2ebd6.s2mi"), "s2mi", ["--allow-legacy-trailing-byte"]),
            "matchmaker" or "localized" or "unresolved" =>
                (FixtureFiles.ReadBytes("matchmaker-headers/114b22a83e8e536d559de2bd386db4958c41cea8a8a4ea5088aa920dce43d79b.s2qh"), "s2qh",
                name == "matchmaker" ? [] : ["--s2ql-directory", tables, "--locale", name == "localized" ? "enUS" : "zzZZ"]),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
    }
}

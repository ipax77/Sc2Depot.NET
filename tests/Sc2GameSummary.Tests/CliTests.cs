using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Sc2GameSummary.Cli;
using Sc2GameSummary.Tests.Fixtures;

namespace Sc2GameSummary.Tests;

/// <summary>Verifies CLI exit codes, streams, and lossless JSON conventions.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class CliTests
{
    /// <summary>Rejects invalid arguments before trying to parse input.</summary>
    [TestMethod]
    [DataRow(new string[] { })]
    [DataRow(new[] { "--unknown" })]
    [DataRow(new[] { "one", "two" })]
    [DataRow(new[] { "--help", "one" })]
    public void InvalidArgumentsReturnUsageError(string[] args)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(2, CliApplication.Run(args, Stream.Null, output, error));
        Assert.AreEqual("", output.ToString());
        Assert.IsFalse(string.IsNullOrEmpty(error.ToString()));
    }

    /// <summary>Help and version need no input and write only to stdout.</summary>
    [TestMethod]
    [DataRow("--help", "Usage: sc2gs")]
    [DataRow("-h", "Usage: sc2gs")]
    [DataRow("--version", "0.1.0-preview.1")]
    public void InformationalOptionsSucceed(string argument, string expected)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(0, CliApplication.Run([argument], Stream.Null, output, error));
        StringAssert.Contains(output.ToString(), expected, StringComparison.Ordinal);
        Assert.AreEqual("", error.ToString());
    }

    /// <summary>Bad containers and missing paths fail without emitting partial JSON.</summary>
    [TestMethod]
    [DataRow("-")]
    [DataRow("does-not-exist.s2gs")]
    public void InvalidInputReturnsFailure(string path)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        Assert.AreEqual(1, CliApplication.Run([path], Stream.Null, output, error));
        Assert.AreEqual("", output.ToString());
        StringAssert.Contains(error.ToString(), "sc2gs:", StringComparison.Ordinal);
    }

    /// <summary>Export preserves player positions, all samples, and original integer precision.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ExportsSummaryAndOptionalRawRoots(bool raw)
    {
        string file = Directory.GetFiles(FixtureFiles.DirectoryPath, "*.s2gs")[0];
        byte[] bytes = File.ReadAllBytes(file);
        GameSummary expected = GameSummaryParser.Parse(bytes);
        using MemoryStream input = new(bytes);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);
        string[] args = raw ? ["--raw", "--compact", "-"] : ["--", file];
        Assert.AreEqual(0, CliApplication.Run(args, input, output, error));
        Assert.AreEqual("", error.ToString());
        Assert.IsTrue(input.CanRead);
        using JsonDocument document = JsonDocument.Parse(output.ToString());
        Assert.AreEqual(1, document.RootElement.GetProperty("formatVersion").GetInt32());
        JsonElement summary = document.RootElement.GetProperty("summary");
        Assert.AreEqual(expected.SimulationTime?.ToString(CultureInfo.InvariantCulture), summary.GetProperty("simulationTime").GetString());
        Assert.AreEqual(expected.Players.Count, summary.GetProperty("players").GetArrayLength());
        Assert.AreEqual(expected.Map?.Speed?.ToString(), summary.GetProperty("map").GetProperty("speed").GetString());
        JsonElement statistics = summary.GetProperty("statistics");
        Assert.IsFalse(statistics.TryGetProperty("byKey", out _));
        Assert.IsFalse(summary.GetProperty("players")[0].TryGetProperty("raw", out _));
        Assert.AreEqual(expected.Statistics.Instances.Sum(instance => instance.PlayerValues.Sum(series => series.Samples.Count)),
            statistics.GetProperty("instances").EnumerateArray().Sum(instance =>
                instance.GetProperty("playerValues").EnumerateArray().Sum(series => series.GetProperty("samples").GetArrayLength())));
        Assert.AreEqual(raw, summary.TryGetProperty("roots", out JsonElement roots));
        if (raw)
        {
            Assert.AreEqual(expected.Roots.Count, roots.GetArrayLength());
            for (int index = 0; index < expected.Roots.Count; index++)
            {
                CollectionAssert.AreEqual(expected.Roots[index].WireBytes.ToArray(), roots[index].GetProperty("wireBytes").GetBytesFromBase64());
            }

            Assert.IsFalse(output.ToString().TrimEnd().Contains('\n', StringComparison.Ordinal));
        }
    }

    /// <summary>Integers beyond JavaScript precision remain exact in the exported raw tree.</summary>
    [TestMethod]
    public void RawExportPreservesLargeIntegers()
    {
        GameSummary summary = GameSummaryParser.Parse(SummaryWireFixture.Container(SummaryWireFixture.Payload()));
        using JsonDocument document = JsonDocument.Parse(SummaryJson.Serialize(summary, true, true));
        Assert.AreEqual("18446744073709551615", document.RootElement.GetProperty("summary").GetProperty("simulationTime").GetString());
        JsonElement roots = document.RootElement.GetProperty("summary").GetProperty("roots");
        for (int index = 0; index < summary.Roots.Count; index++)
        {
            VerifyNode(summary.Roots[index], roots[index]);
        }
    }

    private static void VerifyNode(SummaryValue expected, JsonElement actual)
    {
        Assert.AreEqual(expected.Number?.ToString(CultureInfo.InvariantCulture), actual.GetProperty("number").GetString());
        if (expected.Child is SummaryValue child)
        {
            VerifyNode(child, actual.GetProperty("child"));
        }

        if (expected.Items is { } items)
        {
            for (int index = 0; index < items.Count; index++)
            {
                VerifyNode(items[index], actual.GetProperty("items")[index]);
            }
        }

        if (expected.Fields is { } fields)
        {
            for (int index = 0; index < fields.Count; index++)
            {
                VerifyNode(fields[index].Value, actual.GetProperty("fields")[index].GetProperty("value"));
            }
        }
    }
}

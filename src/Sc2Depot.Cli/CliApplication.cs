using System.Reflection;

namespace Sc2Depot.Cli;

internal static class CliApplication
{
    private const string Help = """
        Usage: sc2depot [--raw] [--compact] [--strict] [--] <file.s2gs|->

        Parse one local S2GS file and write JSON to standard output.
        Use - to read binary S2GS data from standard input.

          --raw       Include complete decoded roots and their original wire bytes.
          --compact   Write compact JSON instead of indented JSON.
          --strict    Enforce the pinned schema's bounds and string validity.
          --help, -h  Show this help.
          --version   Show the tool version.
          --          Treat subsequent arguments as paths, even if they start with -.

        Exit codes: 0 success; 1 input, parse or output error; 2 invalid arguments.
        No network access or localization downloads are performed.
        """;

    internal static int Run(string[] args, Stream input, TextWriter output, TextWriter error)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Help);
            return 0;
        }

        if (args is ["--version"])
        {
            string? version = typeof(CliApplication).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            output.WriteLine(version?.Split('+')[0]);
            return 0;
        }

        string? path = null;
        bool raw = false;
        bool compact = false;
        bool strict = false;
        bool pathsOnly = false;
        foreach (string argument in args)
        {
            if (!pathsOnly)
            {
                switch (argument)
                {
                    case "--raw": raw = true; continue;
                    case "--compact": compact = true; continue;
                    case "--strict": strict = true; continue;
                    case "--": pathsOnly = true; continue;
                }

                if (argument.StartsWith('-') && argument != "-")
                {
                    error.WriteLine($"Unknown option: {argument}. Use --help for usage.");
                    return 2;
                }
            }

            if (path is not null || string.IsNullOrWhiteSpace(argument))
            {
                error.WriteLine("Expected exactly one input path. Use --help for usage.");
                return 2;
            }

            path = argument;
        }

        if (path is null)
        {
            error.WriteLine("An input path is required. Use --help for usage.");
            return 2;
        }

        try
        {
            GameSummaryParseOptions options = new() { StrictSchemaBounds = strict };
            GameSummary summary;
            if (path == "-")
            {
                summary = GameSummaryParser.Parse(input, options);
            }
            else
            {
                using FileStream file = File.OpenRead(path);
                summary = GameSummaryParser.Parse(file, options);
            }

            output.WriteLine(SummaryJson.Serialize(summary, raw, compact));
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException
            or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"sc2depot: {exception.Message}");
            return 1;
        }
    }
}

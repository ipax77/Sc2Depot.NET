using System.Reflection;

namespace Sc2Depot.Cli;

internal static class CliApplication
{
    private const string Help = """
        Usage: sc2depot [--format s2gs|s2mh|s2mi|s2qh] [--raw] [--compact] [--strict]
                       [--allow-legacy-trailing-byte] [--] <file|->

        Export one S2GS summary, plain-BSN S2MH header, S2MI map information or S2QH matchmaker header.
        Select the format by file extension (.s2gs, .s2mh, .s2mi or .s2qh, case-insensitive).
        Use - for binary stdin (defaults to S2GS); select other formats with --format.

          --format    Override the extension with s2gs, s2mh, s2mi or s2qh, including for stdin.
          --raw       Include complete decoded roots and their original wire bytes.
          --compact   Write compact JSON instead of indented JSON.
          --strict    Enforce the pinned schema's bounds and string validity.
          --allow-legacy-trailing-byte
                      Accept and preserve a single legacy suffix byte (S2MI only).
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
        bool allowLegacyTrailingByte = false;
        bool pathsOnly = false;
        string? format = null;
        for (int index = 0; index < args.Length; index++)
        {
            string argument = args[index];
            if (!pathsOnly)
            {
                switch (argument)
                {
                    case "--raw": raw = true; continue;
                    case "--compact": compact = true; continue;
                    case "--strict": strict = true; continue;
                    case "--allow-legacy-trailing-byte": allowLegacyTrailingByte = true; continue;
                    case "--": pathsOnly = true; continue;
                    case "--format":
                        if (format is not null || index + 1 >= args.Length || !TryFormat(args[index + 1], out format))
                        {
                            error.WriteLine("Specify --format once with s2gs, s2mh, s2mi or s2qh. Use --help for usage.");
                            return 2;
                        }

                        index++;
                        continue;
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
            if (format is null)
            {
                string extension = Path.GetExtension(path);
                if (path == "-")
                {
                    format = "s2gs";
                }
                else if (!TryFormat(extension.StartsWith('.') ? extension[1..] : extension, out format))
                {
                    error.WriteLine("Cannot select a format: use a .s2gs, .s2mh, .s2mi or .s2qh file, or specify --format s2gs|s2mh|s2mi|s2qh.");
                    return 2;
                }
            }

            if (allowLegacyTrailingByte && format != "s2mi")
            {
                error.WriteLine("--allow-legacy-trailing-byte requires the s2mi format. Use --help for usage.");
                return 2;
            }

            string json;
            if (path == "-")
            {
                json = ParseAndSerialize(input, format, raw, compact, strict, allowLegacyTrailingByte);
            }
            else
            {
                using FileStream file = File.OpenRead(path);
                json = ParseAndSerialize(file, format, raw, compact, strict, allowLegacyTrailingByte);
            }

            output.WriteLine(json);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException
            or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"sc2depot: {exception.Message}");
            return 1;
        }
    }

    private static bool TryFormat(string value, out string? format)
    {
        format = value.Equals("s2gs", StringComparison.OrdinalIgnoreCase) ? "s2gs"
            : value.Equals("s2mh", StringComparison.OrdinalIgnoreCase) ? "s2mh"
            : value.Equals("s2mi", StringComparison.OrdinalIgnoreCase) ? "s2mi"
            : value.Equals("s2qh", StringComparison.OrdinalIgnoreCase) ? "s2qh" : null;
        return format is not null;
    }

    private static string ParseAndSerialize(Stream input, string? format, bool raw, bool compact, bool strict,
        bool allowLegacyTrailingByte) => format switch
        {
            "s2mi" => DepotJson.Serialize(MapInfoParser.Parse(input, new()
            {
                StrictSchemaBounds = strict,
                AllowLegacyTrailingByte = allowLegacyTrailingByte,
            }), raw, compact),
            "s2qh" => DepotJson.Serialize(MatchmakerHeaderParser.Parse(input, new() { StrictSchemaBounds = strict }), raw, compact),
            "s2mh" => DepotJson.Serialize(MapHeaderParser.Parse(input, new() { StrictSchemaBounds = strict }), raw, compact),
            _ => DepotJson.Serialize(GameSummaryParser.Parse(input, new() { StrictSchemaBounds = strict }), raw, compact),
        };
}

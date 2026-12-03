using System.Reflection;

namespace Sc2Depot.Cli;

internal static class CliApplication
{
    private const string Help = """
        Usage: sc2depot [--format s2gs|s2mh|s2mi|s2qh] [--raw] [--compact] [--strict]
                       [--allow-legacy-trailing-byte] [--s2ql-directory <dir> --locale <code> ...]
                       [--] <file|->

        Export one S2GS summary, plain-BSN S2MH header, S2MI map information or S2QH matchmaker header.
        Select the format by file extension (.s2gs, .s2mh, .s2mi or .s2qh, case-insensitive).
        Use - for binary stdin (defaults to S2GS); select other formats with --format.

          --format    Override the extension with s2gs, s2mh, s2mi or s2qh, including for stdin.
          --raw       Include complete decoded roots and their original wire bytes.
          --compact   Write compact JSON instead of indented JSON.
          --strict    Enforce the pinned schema's bounds and string validity.
          --allow-legacy-trailing-byte
                      Accept and preserve a single legacy suffix byte (S2MI only).
          --s2ql-directory
                      Read hash-named .s2ql files from this directory (S2QH only).
          --locale    Exact four-character locale; repeat in fallback order. Requires --s2ql-directory.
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
        string? s2qlDirectory = null;
        List<FourCC> locales = [];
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
                    case "--s2ql-directory":
                        if (s2qlDirectory is not null || index + 1 >= args.Length
                            || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith('-'))
                        {
                            error.WriteLine("Specify --s2ql-directory once with a directory path. Use --help for usage.");
                            return 2;
                        }

                        s2qlDirectory = args[++index];
                        continue;
                    case "--locale":
                        if (index + 1 >= args.Length || args[index + 1].Length != 4
                            || args[index + 1].Any(character => !char.IsAsciiLetterOrDigit(character)))
                        {
                            error.WriteLine("--locale requires exactly four ASCII letters or digits. Use --help for usage.");
                            return 2;
                        }

                        string code = args[++index];
                        locales.Add(new FourCC(((uint)code[0] << 24) | ((uint)code[1] << 16) | ((uint)code[2] << 8) | code[3]));
                        continue;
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

            if ((s2qlDirectory is not null || locales.Count > 0)
                && (format != "s2qh" || s2qlDirectory is null || locales.Count == 0))
            {
                error.WriteLine("S2QL resolution requires s2qh, --s2ql-directory and at least one --locale. Use --help for usage.");
                return 2;
            }

            if (s2qlDirectory is not null && !Directory.Exists(s2qlDirectory))
            {
                throw new DirectoryNotFoundException("The S2QL directory does not exist or is inaccessible.");
            }

            string json;
            if (path == "-")
            {
                json = ParseAndSerialize(input, format, raw, compact, strict, allowLegacyTrailingByte, s2qlDirectory, locales);
            }
            else
            {
                using FileStream file = File.OpenRead(path);
                json = ParseAndSerialize(file, format, raw, compact, strict, allowLegacyTrailingByte, s2qlDirectory, locales);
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
        bool allowLegacyTrailingByte, string? s2qlDirectory, List<FourCC> locales) => format switch
        {
            "s2mi" => DepotJson.Serialize(MapInfoParser.Parse(input, new()
            {
                StrictSchemaBounds = strict,
                AllowLegacyTrailingByte = allowLegacyTrailingByte,
            }), raw, compact),
            "s2qh" => SerializeHeader(MatchmakerHeaderParser.Parse(input, new() { StrictSchemaBounds = strict }),
                raw, compact, s2qlDirectory, locales),
            "s2mh" => DepotJson.Serialize(MapHeaderParser.Parse(input, new() { StrictSchemaBounds = strict }), raw, compact),
            _ => DepotJson.Serialize(GameSummaryParser.Parse(input, new() { StrictSchemaBounds = strict }), raw, compact),
        };

    private static string SerializeHeader(MatchmakerHeader header, bool raw, bool compact, string? directory, List<FourCC> locales)
    {
        if (directory is null)
        {
            return DepotJson.Serialize(header, raw, compact);
        }

        S2qlDirectory tables = new(directory);
        return DepotJson.Serialize(header, header.ResolveStrings(locales, tables.Resolve), raw, compact);
    }
}

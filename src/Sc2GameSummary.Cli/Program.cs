namespace Sc2GameSummary.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        using Stream input = Console.OpenStandardInput();
        return CliApplication.Run(args, input, Console.Out, Console.Error);
    }
}

namespace Sc2Depot.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        using Stream input = Console.OpenStandardInput();
        return CliApplication.Run(args, input, Console.Out, Console.Error);
    }
}

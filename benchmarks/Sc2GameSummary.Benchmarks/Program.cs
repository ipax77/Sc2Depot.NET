using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Sc2GameSummary.Benchmarks;

if (args.Length > 0 && args[0] == "--compare-python")
{
    return PythonComparison.Run(args[1..]);
}

IEnumerable<Summary> summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

return summaries.Any(summary => summary.HasCriticalValidationErrors
    || summary.Reports.Any(report => !report.Success)) ? 1 : 0;

using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Simply.Core;

namespace Simply.Benchmarks;

/// <summary>
/// Runs a benchmark suite the same way for every <c>simply bench</c> subcommand.
/// </summary>
internal static class SuiteRunner
{
    /// <summary>
    /// Checks the build, runs the benchmarks of a suite and turns the outcome into an exit code.
    /// </summary>
    /// <typeparam name="TBenchmarks">The class that holds the benchmarks of the suite.</typeparam>
    /// <param name="suite">The name of the suite, as typed after <c>simply bench</c>.</param>
    /// <param name="options">How to run the suite.</param>
    /// <param name="error">Where to explain why the suite did not run.</param>
    /// <param name="columns">Extra columns for the results table.</param>
    /// <returns><c>0</c> when every case was measured; <c>1</c> otherwise.</returns>
    internal static int Run<TBenchmarks>(string suite, SuiteOptions options, TextWriter error, params IColumn[] columns)
    {
        // The benchmarks and the engine code they measure must both be optimized.
        var nonOptimized = OptimizationCheck.FindNonOptimized([typeof(TBenchmarks).Assembly, typeof(EngineInfo).Assembly]);
        if (nonOptimized.Count > 0)
        {
            error.WriteLine(
                $"simply bench only measures optimized code, but {string.Join(", ", nonOptimized)} "
                + $"{(nonOptimized.Count == 1 ? "was" : "were")} built without optimizations. "
                + $"Build in Release, for example: dotnet run -c Release --project src/Simply.Cli -- bench {suite}");
            return 1;
        }

        var summary = BenchmarkRunner.Run<TBenchmarks>(CreateConfig(options, columns));
        if (summary.HasCriticalValidationErrors)
        {
            error.WriteLine($"BenchmarkDotNet rejected the {suite} suite; see the validation errors above.");
            return 1;
        }

        return summary.Reports.Length > 0 && summary.Reports.All(report => report.Success) ? 0 : 1;
    }

    private static ManualConfig CreateConfig(SuiteOptions options, IColumn[] columns)
    {
        // In-process: no auxiliary project is generated or built, so the published tool works without the sources or the SDK.
        Job job = (options.Quick ? Job.ShortRun : Job.Default).WithToolchain(InProcessEmitToolchain.Instance);
        var config = ManualConfig.Create(DefaultConfig.Instance)
            .AddJob(job.AsDefault())
            .AddColumn(columns);
        return options.ArtifactsPath is null ? config : config.WithArtifactsPath(options.ArtifactsPath);
    }
}

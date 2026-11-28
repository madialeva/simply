using Simply.Benchmarks;
using Simply.Benchmarks.Memory;
using Simply.Core;

namespace Simply.Cli.Tests;

public class SuiteRunnerTests
{
    private static readonly System.Reflection.Assembly[] _measuredAssemblies =
        [typeof(MemoryReadBenchmarks).Assembly, typeof(EngineInfo).Assembly];

    [Fact]
    public void FindNonOptimized_MatchesTheBuildConfiguration()
    {
        var nonOptimized = OptimizationCheck.FindNonOptimized(_measuredAssemblies);

#if DEBUG
        Assert.Equal(["Simply.Benchmarks", "Simply.Core"], nonOptimized);
#else
        Assert.Empty(nonOptimized);
#endif
    }

    [Fact]
    public void Run_WithoutOptimizations_AsksForReleaseWithoutMeasuring()
    {
        Assert.SkipWhen(
            OptimizationCheck.FindNonOptimized(_measuredAssemblies).Count == 0,
            "Only meaningful in a build without optimizations; in Release it would run the whole suite.");
        string artifacts = Path.Combine(Path.GetTempPath(), $"simply-bench-{Guid.NewGuid():N}");
        using var error = new StringWriter();

        int exitCode = SuiteRunner.Run<MemoryReadBenchmarks>("memory", new SuiteOptions(true, artifacts), error);

        Assert.Equal(1, exitCode);
        Assert.Contains("Simply.Benchmarks, Simply.Core were built without optimizations", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("dotnet run -c Release --project src/Simply.Cli -- bench memory", error.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(artifacts), "BenchmarkDotNet must not run, so it must not create the reports directory.");
    }
}

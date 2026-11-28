namespace Simply.Benchmarks.Memory;

/// <summary>
/// Entry point of the memory suite, behind <c>simply bench memory</c>.
/// </summary>
public static class MemorySuite
{
    /// <summary>
    /// Runs the memory read benchmarks and prints their results table.
    /// </summary>
    /// <param name="options">How to run the suite.</param>
    /// <returns><c>0</c> when every case was measured; <c>1</c> otherwise.</returns>
    public static int Run(SuiteOptions options) =>
        SuiteRunner.Run<MemoryReadBenchmarks>("memory", options, Console.Error, new BandwidthColumn());
}

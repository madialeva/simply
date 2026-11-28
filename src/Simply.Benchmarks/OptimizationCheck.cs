using System.Diagnostics;
using System.Reflection;

namespace Simply.Benchmarks;

/// <summary>
/// Finds assemblies compiled without optimizations, whose timings would not represent the engine.
/// </summary>
internal static class OptimizationCheck
{
    /// <summary>
    /// Returns the names of the assemblies whose JIT optimizations are disabled, as in a Debug build.
    /// </summary>
    /// <param name="assemblies">The assemblies to check.</param>
    /// <returns>The names of the non-optimized assemblies, in the given order; empty when all are optimized.</returns>
    internal static IReadOnlyList<string> FindNonOptimized(IEnumerable<Assembly> assemblies) =>
        [.. assemblies
            .Where(assembly => assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true)
            .Select(assembly => assembly.GetName().Name ?? assembly.FullName ?? "?")];
}

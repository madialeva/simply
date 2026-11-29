using System.Globalization;

namespace Simply.Cli;

/// <summary>
/// Formats sizes and rates for the output of the commands, in decimal units as Hugging Face shows them.
/// </summary>
internal static class Units
{
    /// <summary>
    /// Formats a size in bytes, such as <c>1.27 GB</c> or <c>428.7 MB</c>.
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The formatted size.</returns>
    internal static string FormatSize(long bytes) => bytes switch
    {
        >= 1_000_000_000 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1e9:0.00} GB"),
        >= 1_000_000 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1e6:0.0} MB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1e3:0.0} kB"),
    };

    /// <summary>
    /// Formats a rate in megabytes per second, such as <c>52.1 MB/s</c>.
    /// </summary>
    /// <param name="bytes">The bytes processed.</param>
    /// <param name="elapsed">The time it took.</param>
    /// <returns>The formatted rate, or an empty string if nothing has been processed yet.</returns>
    internal static string FormatRate(long bytes, TimeSpan elapsed) => bytes > 0 && elapsed > TimeSpan.Zero
        ? string.Create(CultureInfo.InvariantCulture, $"{bytes / 1e6 / elapsed.TotalSeconds:0.0} MB/s")
        : string.Empty;
}

using System.Diagnostics;
using System.Globalization;
using Simply.Core.Store;

namespace Simply.Cli.Commands;

/// <summary>
/// Shows the progress of verifying or downloading one model, for <c>simply pull</c> and <c>simply list --verify</c>.
/// </summary>
/// <remarks>
/// On a terminal it redraws a single line every half second. When the output is redirected it writes one
/// line when each phase starts and another when it ends, so that logs stay readable.
/// </remarks>
/// <param name="model">The model being verified or downloaded.</param>
/// <param name="writer">Where the progress is written, usually the standard error.</param>
/// <param name="interactive">Whether the writer is a terminal that can redraw a line.</param>
internal sealed class ModelProgress(ModelReference model, TextWriter writer, bool interactive) : IProgress<DownloadProgress>
{
    private static readonly TimeSpan _redrawInterval = TimeSpan.FromSeconds(0.5);

    private DownloadPhase? _phase;
    private DownloadProgress _last;
    private long _phaseStartTime;
    private long _lastReportTime;
    private long _phaseStartBytes;
    private long _lastDrawTime;
    private int _lineLength;

    /// <inheritdoc/>
    public void Report(DownloadProgress value)
    {
        long now = Stopwatch.GetTimestamp();
        if (value.Phase != _phase)
        {
            EndPhase();
            _phase = value.Phase;
            _phaseStartTime = now;
            _phaseStartBytes = value.Completed;
            _lastDrawTime = 0;
            if (!interactive)
            {
                writer.WriteLine(StartLine(value));
            }
        }

        _last = value;
        _lastReportTime = now;
        if (interactive && (Stopwatch.GetElapsedTime(_lastDrawTime, now) >= _redrawInterval || value.Completed == value.Total))
        {
            Draw();
            _lastDrawTime = now;
        }
    }

    /// <summary>
    /// Ends the progress of the model: clears the line on a terminal, or writes the end line when redirected.
    /// </summary>
    public void Complete()
    {
        EndPhase();
        _phase = null;
    }

    private void EndPhase()
    {
        if (_phase is null)
        {
            return;
        }

        if (interactive)
        {
            writer.Write('\r' + new string(' ', _lineLength) + '\r');
            _lineLength = 0;
        }
        else
        {
            // The phase ends with its last report, not when the next one starts after waiting for the server.
            long bytes = _last.Completed - _phaseStartBytes;
            var elapsed = Stopwatch.GetElapsedTime(_phaseStartTime, _lastReportTime);
            string verb = _phase == DownloadPhase.Verifying ? "Verified" : "Received";
            string rate = Units.FormatRate(bytes, elapsed);
            writer.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{verb} {Units.FormatSize(bytes)} of {model} in {elapsed.TotalSeconds:0.0} s{(rate.Length > 0 ? $" ({rate})" : "")}"));
        }
    }

    private void Draw()
    {
        var elapsed = Stopwatch.GetElapsedTime(_phaseStartTime);
        string verb = _last.Phase == DownloadPhase.Verifying ? "Verifying" : "Downloading";
        double percent = _last.Total > 0 ? 100.0 * _last.Completed / _last.Total : 100.0;
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{verb} {model}  {percent,5:0.0}%  {Units.FormatSize(_last.Completed)} / {Units.FormatSize(_last.Total)}  " +
            $"{Units.FormatRate(_last.Completed - _phaseStartBytes, elapsed)}");
        writer.Write('\r' + line.PadRight(_lineLength));
        _lineLength = line.Length;
    }

    private string StartLine(DownloadProgress value) => value switch
    {
        { Phase: DownloadPhase.Verifying } => $"Verifying {model} ({Units.FormatSize(value.Total)})",
        { Completed: 0 } => $"Downloading {model} ({Units.FormatSize(value.Total)})",
        _ => $"Resuming {model} at {Units.FormatSize(value.Completed)} of {Units.FormatSize(value.Total)}",
    };
}

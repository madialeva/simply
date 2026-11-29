namespace Simply.Cli;

/// <summary>
/// The exit codes of the commands of <c>simply</c>.
/// </summary>
internal static class ExitCodes
{
    /// <summary>
    /// The command did what it was asked.
    /// </summary>
    internal const int Success = 0;

    /// <summary>
    /// The command failed; its message on the standard error says why.
    /// </summary>
    internal const int Failure = 1;

    /// <summary>
    /// The command was stopped with Ctrl+C, as a shell reports a process stopped by SIGINT.
    /// </summary>
    internal const int Cancelled = 130;
}

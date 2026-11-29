namespace Simply.Cli;

/// <summary>
/// Entry point for the <c>simply</c> command-line tool.
/// </summary>
internal static class Program
{
    // Asynchronous, so that System.CommandLine turns Ctrl+C into the cancellation of commands such as pull.
    private static Task<int> Main(string[] args) => SimplyCommand.Create().Parse(args).InvokeAsync();
}

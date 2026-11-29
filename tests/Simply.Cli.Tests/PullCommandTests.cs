using Simply.Cli.Commands;
using Simply.Core.Store;

namespace Simply.Cli.Tests;

public class PullCommandTests
{
    [Theory]
    [InlineData("pull qwen2.5-0.5b-instruct:q4_0")]
    [InlineData("pull --all")]
    [InlineData("pull --help")]
    public void ValidCommandLine_ParsesWithoutErrors(string commandLine)
    {
        var result = SimplyCommand.Create().Parse(commandLine);

        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("pull")]
    [InlineData("pull stories260k:f32 --all")]
    [InlineData("pull stories260k:f32 qwen2.5-0.5b-instruct:q4_0")]
    [InlineData("pull --everything")]
    public void InvalidCommandLine_ReportsAnError(string commandLine)
    {
        var result = SimplyCommand.Create().Parse(commandLine);

        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Progress_Redirected_WritesALineWhenEachPhaseStartsAndEnds()
    {
        var output = new StringWriter();
        var progress = new PullProgress(ModelReference.Parse("stories260k:f32"), output, interactive: false);

        progress.Report(new DownloadProgress(DownloadPhase.Verifying, 0, 500_000));
        progress.Report(new DownloadProgress(DownloadPhase.Verifying, 500_000, 500_000));
        progress.Report(new DownloadProgress(DownloadPhase.Downloading, 500_000, 1_185_376));
        progress.Report(new DownloadProgress(DownloadPhase.Downloading, 1_185_376, 1_185_376));
        progress.Complete();

        string[] lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.Equal("Verifying stories260k:f32 (500.0 kB)", lines[0]);
        Assert.StartsWith("Verified 500.0 kB of stories260k:f32 in ", lines[1], StringComparison.Ordinal);
        Assert.Equal("Resuming stories260k:f32 at 500.0 kB of 1.2 MB", lines[2]);
        Assert.StartsWith("Received 685.4 kB of stories260k:f32 in ", lines[3], StringComparison.Ordinal);
        Assert.DoesNotContain('\r', output.ToString());
    }

    [Fact]
    public void Progress_Interactive_ClearsItsLineWhenComplete()
    {
        var output = new StringWriter();
        var progress = new PullProgress(ModelReference.Parse("stories260k:f32"), output, interactive: true);

        progress.Report(new DownloadProgress(DownloadPhase.Downloading, 0, 1_185_376));
        progress.Report(new DownloadProgress(DownloadPhase.Downloading, 1_185_376, 1_185_376));
        progress.Complete();

        string text = output.ToString();
        Assert.Contains("Downloading stories260k:f32  100.0%  1.2 MB / 1.2 MB", text, StringComparison.Ordinal);
        Assert.EndsWith("\r", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', text);
    }
}

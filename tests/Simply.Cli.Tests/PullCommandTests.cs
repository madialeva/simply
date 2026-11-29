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
}

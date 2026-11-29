using Simply.Cli.Commands;
using Simply.Core.Store;

namespace Simply.Cli.Tests;

public sealed class ListCommandTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("simply-list-tests-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void List_ParsesWithoutErrors()
    {
        Assert.Empty(SimplyCommand.Create().Parse("list").Errors);
    }

    [Fact]
    public void List_WithAnArgument_ReportsAnError()
    {
        Assert.NotEmpty(SimplyCommand.Create().Parse("list stories260k:f32").Errors);
    }

    [Fact]
    public void Write_ShowsEachModelWithItsSizeAndState()
    {
        var catalog = ModelCatalog.Default;
        var store = new ModelStore(_root.FullName);
        var stories = catalog.Find("stories260k:f32");
        using (var file = File.Create(store.GetPath(stories)))
        {
            file.SetLength(stories.Size);
        }

        File.WriteAllBytes(store.GetPartialPath(catalog.Find("qwen2.5-0.5b-instruct:q8_0")), new byte[10]);
        var output = new StringWriter();

        ListCommand.Write(catalog, store, output);

        string[] lines = output.ToString().Split(Environment.NewLine);
        Assert.Equal(
            [
                "MODEL                            SIZE   STATUS",
                "qwen2.5-0.5b-instruct:f16     1.27 GB   missing",
                "qwen2.5-0.5b-instruct:q8_0   675.7 MB   incomplete",
                "qwen2.5-0.5b-instruct:q4_0   428.7 MB   missing",
                "stories260k:f32                1.2 MB   downloaded",
                "",
                $"Models directory: {_root.FullName}",
                "",
            ],
            lines);
    }
}

using System.Security.Cryptography;
using System.Text;
using Simply.Cli.Commands;
using Simply.Core.Store;

namespace Simply.Cli.Tests;

public sealed class ListCommandTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("simply-list-tests-");

    public void Dispose() => _root.Delete(recursive: true);

    [Theory]
    [InlineData("list")]
    [InlineData("list --verify")]
    public void ValidCommandLine_ParsesWithoutErrors(string commandLine)
    {
        Assert.Empty(SimplyCommand.Create().Parse(commandLine).Errors);
    }

    [Theory]
    [InlineData("list stories260k:f32")]
    [InlineData("list --hash")]
    public void InvalidCommandLine_ReportsAnError(string commandLine)
    {
        Assert.NotEmpty(SimplyCommand.Create().Parse(commandLine).Errors);
    }

    [Fact]
    public async Task Run_ShowsEachModelWithItsSizeAndState()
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
        var error = new StringWriter();

        int exitCode = await RunAsync(catalog, store, verify: false, output, error);

        Assert.Equal(0, exitCode);
        Assert.Equal(
            [
                "MODEL                            SIZE   STATUS",
                "qwen2.5-0.5b-instruct:f32     2.53 GB   missing",
                "qwen2.5-0.5b-instruct:f16     1.27 GB   missing",
                "qwen2.5-0.5b-instruct:q8_0   675.7 MB   incomplete",
                "qwen2.5-0.5b-instruct:q4_0   428.7 MB   missing",
                "stories260k:f32                1.2 MB   downloaded",
                "",
                $"Models directory: {_root.FullName}",
                "",
            ],
            output.ToString().Split(Environment.NewLine));
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task Run_WithoutVerify_DoesNotNoticeADamagedModelOfTheRightSize()
    {
        var (catalog, store) = CreateCatalogWithIntactDamagedAndMissingModels();
        var output = new StringWriter();

        int exitCode = await RunAsync(catalog, store, verify: false, output, new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Equal(["downloaded", "downloaded", "missing"], Statuses(output));
    }

    [Fact]
    public async Task Run_WithVerify_MarksDamagedModelsAndFails()
    {
        var (catalog, store) = CreateCatalogWithIntactDamagedAndMissingModels();
        var output = new StringWriter();
        var error = new StringWriter();

        int exitCode = await RunAsync(catalog, store, verify: true, output, error);

        Assert.Equal(1, exitCode);
        Assert.Equal(["verified", "damaged", "missing"], Statuses(output));
        Assert.Contains("damaged:f32 does not match the catalog. Run 'simply pull damaged:f32' to download it.", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("intact:f32 does not match", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WithVerify_IntactModelsSucceed()
    {
        var (catalog, store) = CreateCatalogWithIntactDamagedAndMissingModels();
        File.Delete(store.GetPath(catalog.Find("damaged:f32")));
        var output = new StringWriter();

        int exitCode = await RunAsync(catalog, store, verify: true, output, new StringWriter());

        Assert.Equal(0, exitCode);
        Assert.Equal(["verified", "missing", "missing"], Statuses(output));
    }

    private static Task<int> RunAsync(ModelCatalog catalog, ModelStore store, bool verify, TextWriter output, TextWriter error) =>
        ListCommand.RunAsync(catalog, store, verify, output, error, interactive: false, TestContext.Current.CancellationToken);

    private static string[] Statuses(StringWriter output) =>
        [.. output.ToString().Split(Environment.NewLine).Skip(1).TakeWhile(line => line.Length > 0).Select(line => line.Split(' ')[^1])];

    private (ModelCatalog Catalog, ModelStore Store) CreateCatalogWithIntactDamagedAndMissingModels()
    {
        byte[] content = Encoding.UTF8.GetBytes("a tiny model for the tests");
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        string json = $$"""
            { "models": [ {{Entry("intact")}}, {{Entry("damaged")}}, {{Entry("missing")}} ] }
            """;
        var catalog = ModelCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var store = new ModelStore(_root.FullName);

        File.WriteAllBytes(store.GetPath(catalog.Find("intact:f32")), content);
        byte[] damaged = (byte[])content.Clone();
        damaged[0] ^= 0xFF;
        File.WriteAllBytes(store.GetPath(catalog.Find("damaged:f32")), damaged);
        return (catalog, store);

        string Entry(string name) => $$"""
            { "name": "{{name}}", "tag": "f32", "repository": "owner/repo", "revision": "{{new string('a', 40)}}",
              "file": "{{name}}.gguf", "size": {{content.Length}}, "sha256": "{{sha256}}" }
            """;
    }
}

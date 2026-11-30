using System.Security.Cryptography;
using System.Text;
using Simply.Cli.Commands;
using Simply.Core.Store;

namespace Simply.Cli.Tests;

/// <summary>
/// Runs <c>simply pull</c> on a test catalog whose downloadable model is already on disk, so that no test
/// uses the network.
/// </summary>
public sealed class PullCommandRunTests : IDisposable
{
    private static readonly byte[] _content = Encoding.UTF8.GetBytes("a tiny model for the tests");

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("simply-pull-tests-");
    private readonly ModelCatalog _catalog;
    private readonly ModelStore _store;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public PullCommandRunTests()
    {
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(_content));
        string json = $$"""
            { "models": [
              { "name": "tiny", "tag": "f32", "file": "tiny-f32.gguf", "size": {{_content.Length}}, "sha256": "{{sha256}}",
                "repository": "owner/repo", "revision": "{{new string('a', 40)}}" },
              { "name": "tiny", "tag": "f16", "file": "tiny-f16.gguf", "size": {{_content.Length}}, "sha256": "{{sha256}}",
                "derivedFrom": "tiny:f32" }
            ] }
            """;
        _catalog = ModelCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        _store = new ModelStore(_root.FullName);
        File.WriteAllBytes(_store.GetPath(_catalog.Find("tiny:f32")), _content);
    }

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task All_DerivedModelMissing_IsReportedWithoutFailing()
    {
        int exitCode = await RunAsync(reference: null, all: true);

        Assert.Equal(0, exitCode);
        Assert.Contains("tiny:f32 is up to date", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Skipping tiny:f16", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task All_DerivedModelDamaged_Fails()
    {
        byte[] damaged = (byte[])_content.Clone();
        damaged[0] ^= 0xFF;
        File.WriteAllBytes(_store.GetPath(_catalog.Find("tiny:f16")), damaged);

        int exitCode = await RunAsync(reference: null, all: true);

        Assert.Equal(1, exitCode);
        Assert.Contains("tiny:f16 does not match the catalog", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pull_DerivedModelMissing_Fails()
    {
        int exitCode = await RunAsync("tiny:f16", all: false);

        Assert.Equal(1, exitCode);
        Assert.Contains("derived from tiny:f32", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pull_DerivedModelOnDisk_IsUpToDate()
    {
        File.WriteAllBytes(_store.GetPath(_catalog.Find("tiny:f16")), _content);

        int exitCode = await RunAsync("tiny:f16", all: false);

        Assert.Equal(0, exitCode);
        Assert.Contains("tiny:f16 is up to date", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListVerify_DerivedModelDamaged_GivesTheScript()
    {
        byte[] damaged = (byte[])_content.Clone();
        damaged[0] ^= 0xFF;
        File.WriteAllBytes(_store.GetPath(_catalog.Find("tiny:f16")), damaged);

        int exitCode = await ListCommand.RunAsync(
            _catalog, _store, verify: true, _output, _error, interactive: false, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Contains("tiny:f16 does not match the catalog. It is derived from tiny:f32", _error.ToString(), StringComparison.Ordinal);
    }

    private async Task<int> RunAsync(string? reference, bool all)
    {
        using var downloader = new ModelDownloader();
        return await PullCommand.RunAsync(
            _catalog, _store, downloader, reference, all, _output, _error, interactive: false, TestContext.Current.CancellationToken);
    }
}

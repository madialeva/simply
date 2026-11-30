using System.Security.Cryptography;
using Simply.Core.Store;

namespace Simply.Core.Tests.Store;

public sealed class ModelStoreTests : IDisposable
{
    private static readonly ModelEntry _model =
        new("tiny", "f32", "tiny-f32.gguf", 16, new string('b', 64), Repository: "owner/repo", Revision: new string('a', 40));

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("simply-store-tests-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void Locate_Variable_TakesPrecedenceOverAnyClone()
    {
        string clone = CreateClone("clone");

        var store = ModelStore.Locate("models", ExecutableIn(clone), _root.FullName);

        Assert.Equal(Path.Combine(_root.FullName, "models"), store.DirectoryPath);
    }

    [Fact]
    public void Locate_ExecutableInAClone_UsesItsArtifactsModels()
    {
        string clone = CreateClone("clone");
        string other = CreateClone("other");

        var store = ModelStore.Locate(null, ExecutableIn(clone), other);

        Assert.Equal(Path.Combine(clone, "artifacts", "models"), store.DirectoryPath);
    }

    [Fact]
    public void Locate_OnlyCurrentDirectoryInAClone_UsesItsArtifactsModels()
    {
        string clone = CreateClone("clone");
        string current = Directory.CreateDirectory(Path.Combine(clone, "src", "Simply.Core")).FullName;
        string executable = Directory.CreateDirectory(Path.Combine(_root.FullName, "published")).FullName;

        var store = ModelStore.Locate("  ", executable, current);

        Assert.Equal(Path.Combine(clone, "artifacts", "models"), store.DirectoryPath);
    }

    [Fact]
    public void Locate_NoCloneAndNoVariable_ExplainsHowToSetIt()
    {
        string executable = Directory.CreateDirectory(Path.Combine(_root.FullName, "published")).FullName;
        string current = Directory.CreateDirectory(Path.Combine(_root.FullName, "elsewhere")).FullName;

        var exception = Assert.Throws<ModelStoreException>(() => ModelStore.Locate(null, executable, current));

        Assert.Contains(ModelStore.DirectoryVariable, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Locate_FromTheTests_FindsThisClone()
    {
        var store = ModelStore.Locate(null, AppContext.BaseDirectory, _root.FullName);

        Assert.EndsWith(Path.Combine("artifacts", "models"), store.DirectoryPath, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(store.DirectoryPath, "..", "..", "Simply.slnx")));
    }

    [Fact]
    public void GetState_ReflectsTheFilesInTheDirectory()
    {
        var store = new ModelStore(_root.FullName);
        Assert.Equal(ModelState.Missing, store.GetState(_model));

        File.WriteAllBytes(store.GetPartialPath(_model), new byte[4]);
        Assert.Equal(ModelState.Incomplete, store.GetState(_model));

        File.Delete(store.GetPartialPath(_model));
        File.WriteAllBytes(store.GetPath(_model), new byte[15]);
        Assert.Equal(ModelState.Incomplete, store.GetState(_model));

        File.WriteAllBytes(store.GetPath(_model), new byte[16]);
        Assert.Equal(ModelState.Downloaded, store.GetState(_model));
    }

    [Fact]
    public void GetDownloadedPath_DownloadedModel_ReturnsItsPath()
    {
        var store = new ModelStore(_root.FullName);
        File.WriteAllBytes(store.GetPath(_model), new byte[16]);

        Assert.Equal(Path.Combine(_root.FullName, "tiny-f32.gguf"), store.GetDownloadedPath(_model));
    }

    [Fact]
    public void GetDownloadedPath_ModelNotDownloaded_GivesThePullCommand()
    {
        var store = new ModelStore(_root.FullName);

        var exception = Assert.Throws<ModelStoreException>(() => store.GetDownloadedPath("stories260k:f32"));

        Assert.Contains("simply pull stories260k:f32", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetDownloadedPath_DerivedModelNotGenerated_GivesTheScript()
    {
        var store = new ModelStore(_root.FullName);
        var derived = _model with { Tag = "f16", FileName = "tiny-f16.gguf", Repository = null, Revision = null, DerivedFrom = "tiny:f32" };

        var exception = Assert.Throws<ModelStoreException>(() => store.GetDownloadedPath(derived));

        Assert.Contains("derived from tiny:f32", exception.Message, StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("simply pull", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VerifyAsync_ChecksTheSizeAndTheHash()
    {
        byte[] content = [.. Enumerable.Range(0, 16).Select(i => (byte)i)];
        var model = _model with { Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)) };
        var store = new ModelStore(_root.FullName);
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.False(await store.VerifyAsync(model, cancellationToken: cancellationToken));

        File.WriteAllBytes(store.GetPath(model), content[..15]);
        Assert.False(await store.VerifyAsync(model, cancellationToken: cancellationToken));

        byte[] damaged = (byte[])content.Clone();
        damaged[^1] ^= 0xFF;
        File.WriteAllBytes(store.GetPath(model), damaged);
        Assert.False(await store.VerifyAsync(model, cancellationToken: cancellationToken));

        File.WriteAllBytes(store.GetPath(model), content);
        var reports = new List<DownloadProgress>();
        Assert.True(await store.VerifyAsync(model, new SynchronousProgress(reports.Add), cancellationToken));
        Assert.Equal(new DownloadProgress(DownloadPhase.Verifying, 16, 16), reports[^1]);
    }

    private string CreateClone(string name)
    {
        string clone = Directory.CreateDirectory(Path.Combine(_root.FullName, name)).FullName;
        File.WriteAllText(Path.Combine(clone, "Simply.slnx"), "<Solution />");
        return clone;
    }

    private static string ExecutableIn(string clone) =>
        Directory.CreateDirectory(Path.Combine(clone, "artifacts", "bin", "Simply.Cli", "debug")).FullName;

    private sealed class SynchronousProgress(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => report(value);
    }
}

using System.Net;
using System.Security.Cryptography;
using Simply.Core.Store;

namespace Simply.Core.Tests.Store;

public sealed class ModelDownloaderTests : IDisposable
{
    // Several chunks of the fake server and more than one buffer of the downloader.
    private static readonly byte[] _content = CreateContent(3 * 1024 * 1024 + 123);

    private static readonly ModelEntry _model = new(
        "tiny", "f32", "tiny-f32.gguf", _content.Length, Convert.ToHexStringLower(SHA256.HashData(_content)), Repository: "owner/repo", Revision: new string('a', 40));

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("simply-download-tests-");
    private readonly ModelStore _store;
    private readonly FakeModelServer _server = new(_content);
    private readonly ModelDownloader _downloader;

    public ModelDownloaderTests()
    {
        _store = new ModelStore(Path.Combine(_root.FullName, "models"));
        _downloader = new ModelDownloader(_server, disposeHandler: false);
    }

    public void Dispose()
    {
        _downloader.Dispose();
        _server.Dispose();
        _root.Delete(recursive: true);
    }

    [Fact]
    public async Task Pull_MissingModel_DownloadsAndVerifiesIt()
    {
        var progress = new ProgressRecorder();

        var outcome = await _downloader.PullAsync(_model, _store, progress, TestContext.Current.CancellationToken);

        Assert.Equal(DownloadOutcome.Downloaded, outcome);
        AssertDownloaded();
        var request = Assert.Single(_server.Requests);
        Assert.Equal(_model.DownloadUri, request.RequestUri);
        Assert.Null(request.Headers.Range);
        Assert.Equal("simply/1.0.0", request.Headers.UserAgent.ToString());
        Assert.Equal(new DownloadProgress(DownloadPhase.Downloading, 0, _content.Length), progress.Reports[0]);
        Assert.Equal(new DownloadProgress(DownloadPhase.Downloading, _content.Length, _content.Length), progress.Reports[^1]);
    }

    [Fact]
    public async Task Pull_HashMismatch_ReportsBothHashesAndKeepsNoFile()
    {
        var model = _model with { Sha256 = new string('0', 64) };

        var exception = await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(model, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains(model.Sha256, exception.Message, StringComparison.Ordinal);
        Assert.Contains(_model.Sha256, exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_store.GetPath(model)));
        Assert.False(File.Exists(_store.GetPartialPath(model)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task Pull_SizeMismatch_FailsAndKeepsNoFile(int difference)
    {
        _server.Content = CreateContent(_content.Length + difference);

        var exception = await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains(_model.Size.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_store.GetPath(_model)));
        Assert.False(File.Exists(_store.GetPartialPath(_model)));
    }

    [Fact]
    public async Task Pull_PartialDownload_ResumesWithARange()
    {
        const int Received = 1_000_000;
        WritePartial(_content.AsSpan(0, Received));
        var progress = new ProgressRecorder();

        var outcome = await _downloader.PullAsync(_model, _store, progress, TestContext.Current.CancellationToken);

        Assert.Equal(DownloadOutcome.Downloaded, outcome);
        AssertDownloaded();
        Assert.Equal("bytes=1000000-", Assert.Single(_server.Requests).Headers.Range?.ToString());
        Assert.Equal(
            [
                new DownloadProgress(DownloadPhase.Verifying, 0, Received),
                new DownloadProgress(DownloadPhase.Verifying, Received, Received),
                new DownloadProgress(DownloadPhase.Downloading, Received, _content.Length),
            ],
            progress.Reports[..3]);
        Assert.All(progress.Reports[3..], report => Assert.True(report.Completed > Received));
    }

    [Fact]
    public async Task Pull_ServerIgnoresTheRange_StartsAgain()
    {
        _server.IgnoreRange = true;
        WritePartial(new byte[1_000_000]);

        await _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken);

        AssertDownloaded();
        Assert.NotNull(Assert.Single(_server.Requests).Headers.Range);
    }

    [Fact]
    public async Task Pull_PartialLargerThanTheModel_IsDiscarded()
    {
        WritePartial(new byte[_content.Length + 1]);

        await _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken);

        AssertDownloaded();
        Assert.Null(Assert.Single(_server.Requests).Headers.Range);
    }

    [Fact]
    public async Task Pull_DamagedPartial_FailsAndDeletesIt()
    {
        byte[] damaged = _content[..1_000_000];
        damaged[10] ^= 0xFF;
        WritePartial(damaged);

        await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.False(File.Exists(_store.GetPath(_model)));
        Assert.False(File.Exists(_store.GetPartialPath(_model)));
    }

    [Fact]
    public async Task Pull_ValidModelAlreadyPresent_DownloadsNothing()
    {
        Directory.CreateDirectory(_store.DirectoryPath);
        File.WriteAllBytes(_store.GetPath(_model), _content);
        var progress = new ProgressRecorder();

        var outcome = await _downloader.PullAsync(_model, _store, progress, TestContext.Current.CancellationToken);

        Assert.Equal(DownloadOutcome.UpToDate, outcome);
        Assert.Empty(_server.Requests);
        Assert.All(progress.Reports, report => Assert.Equal(DownloadPhase.Verifying, report.Phase));
        Assert.Equal(_content.Length, progress.Reports[^1].Completed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pull_DamagedModel_IsReplaced(bool sameSize)
    {
        byte[] damaged = sameSize ? (byte[])_content.Clone() : _content[..^1];
        damaged[0] ^= 0xFF;
        Directory.CreateDirectory(_store.DirectoryPath);
        File.WriteAllBytes(_store.GetPath(_model), damaged);

        var outcome = await _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DownloadOutcome.Replaced, outcome);
        AssertDownloaded();
    }

    [Fact]
    public async Task Pull_Cancelled_KeepsThePartialDownloadToResumeIt()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _server.OnChunkSent = sent =>
        {
            if (sent >= 5 * FakeModelServer.ChunkSize)
            {
                cancellation.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _downloader.PullAsync(_model, _store, cancellationToken: cancellation.Token));

        long kept = new FileInfo(_store.GetPartialPath(_model)).Length;
        Assert.InRange(kept, 1, _content.Length - 1);
        Assert.False(File.Exists(_store.GetPath(_model)));
        Assert.Equal(ModelState.Incomplete, _store.GetState(_model));

        _server.OnChunkSent = null;
        await _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken);

        AssertDownloaded();
        Assert.Equal($"bytes={kept}-", _server.Requests[^1].Headers.Range?.ToString());
    }

    [Fact]
    public async Task Pull_HttpError_ReportsTheStatus()
    {
        _server.Status = HttpStatusCode.NotFound;

        var exception = await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(_model, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("404", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_store.GetPath(_model)));
        Assert.False(File.Exists(_store.GetPartialPath(_model)));
    }

    [Fact]
    public async Task Pull_DerivedModelOnDisk_IsOnlyVerified()
    {
        var derived = Derived();
        Directory.CreateDirectory(_store.DirectoryPath);
        File.WriteAllBytes(_store.GetPath(derived), _content);

        var outcome = await _downloader.PullAsync(derived, _store, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DownloadOutcome.UpToDate, outcome);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task Pull_DerivedModelMissing_ExplainsHowToGenerateIt()
    {
        var derived = Derived();

        var exception = await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(derived, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("derived from tiny:f16", exception.Message, StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, exception.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
        Assert.False(File.Exists(_store.GetPath(derived)));
    }

    [Fact]
    public async Task Pull_DerivedModelDamaged_IsNotReplaced()
    {
        var derived = Derived();
        byte[] damaged = (byte[])_content.Clone();
        damaged[0] ^= 0xFF;
        Directory.CreateDirectory(_store.DirectoryPath);
        File.WriteAllBytes(_store.GetPath(derived), damaged);

        var exception = await Assert.ThrowsAsync<ModelStoreException>(
            () => _downloader.PullAsync(derived, _store, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("does not match the catalog", exception.Message, StringComparison.Ordinal);
        Assert.Contains(ModelEntry.DeriveScript, exception.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
        Assert.Equal(damaged, File.ReadAllBytes(_store.GetPath(derived)));
    }

    private static ModelEntry Derived() =>
        _model with { FileName = "tiny-derived.gguf", Repository = null, Revision = null, DerivedFrom = "tiny:f16" };

    private void AssertDownloaded()
    {
        Assert.Equal(_content, File.ReadAllBytes(_store.GetPath(_model)));
        Assert.False(File.Exists(_store.GetPartialPath(_model)));
        Assert.Equal(ModelState.Downloaded, _store.GetState(_model));
    }

    private void WritePartial(ReadOnlySpan<byte> bytes)
    {
        Directory.CreateDirectory(_store.DirectoryPath);
        File.WriteAllBytes(_store.GetPartialPath(_model), bytes);
    }

    private static byte[] CreateContent(int length)
    {
        byte[] content = new byte[length];
        new Random(42).NextBytes(content);
        return content;
    }

    private sealed class ProgressRecorder : IProgress<DownloadProgress>
    {
        public List<DownloadProgress> Reports { get; } = [];

        public void Report(DownloadProgress value) => Reports.Add(value);
    }
}

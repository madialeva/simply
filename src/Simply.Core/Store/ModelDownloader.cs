using System.Buffers;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Simply.Core.Store;

/// <summary>
/// Downloads the models of the catalog and verifies their size and SHA-256.
/// </summary>
/// <remarks>
/// <para>
/// A model is written to <c>&lt;file&gt;.partial</c> in the models directory while its SHA-256 is computed,
/// and only moves to its final name when its size and its hash match the catalog. As both files are in the
/// same directory, the move is atomic: the final name either holds a verified model or nothing.
/// </para>
/// <para>
/// A partial download that is interrupted, by a network error or by cancellation, stays on disk, and the
/// next pull resumes it with an HTTP <c>Range</c> request. If the server ignores the range, it starts again.
/// </para>
/// </remarks>
public sealed class ModelDownloader : IDisposable
{
    private const int BufferSize = 1024 * 1024;

    private static readonly TimeSpan _connectTimeout = TimeSpan.FromSeconds(30);

    private readonly HttpClient _client;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelDownloader"/> class that downloads from the network.
    /// </summary>
    public ModelDownloader()
        : this(new SocketsHttpHandler { ConnectTimeout = _connectTimeout }, disposeHandler: true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelDownloader"/> class that sends its requests to a given
    /// handler, which lets tests serve the files from memory.
    /// </summary>
    /// <param name="handler">The handler that sends the requests.</param>
    /// <param name="disposeHandler">Whether disposing the downloader disposes the handler.</param>
    public ModelDownloader(HttpMessageHandler handler, bool disposeHandler)
    {
        // A model takes minutes to download, so only the connection has a time limit, not the whole request.
        _client = new HttpClient(handler, disposeHandler) { Timeout = Timeout.InfiniteTimeSpan };
        string version = typeof(ModelDownloader).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        _client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("simply", version));
    }

    /// <summary>
    /// Makes sure a model is in the models directory with the size and the SHA-256 of the catalog, downloading it
    /// if it is missing or damaged and resuming a partial download if there is one.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <param name="store">The models directory, which is created if it does not exist.</param>
    /// <param name="progress">Receives the progress of the verification and of the download, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the pull. A partial download stays on disk to be resumed.</param>
    /// <returns>Whether the model was already there, has been downloaded or has replaced a damaged file.</returns>
    /// <exception cref="ModelStoreException">
    /// The download failed or does not match the catalog. The message says what happened and whether running the
    /// pull again resumes it.
    /// </exception>
    /// <exception cref="OperationCanceledException">The pull was cancelled.</exception>
    public async Task<DownloadOutcome> PullAsync(
        ModelEntry entry,
        ModelStore store,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(store);

        string path = store.GetPath(entry);
        bool present = File.Exists(path);
        if (present && await IsValidAsync(path, entry, progress, cancellationToken).ConfigureAwait(false))
        {
            return DownloadOutcome.UpToDate;
        }

        Directory.CreateDirectory(store.DirectoryPath);
        try
        {
            await DownloadAsync(entry, path, store.GetPartialPath(entry), progress, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ModelStoreException(
                $"The download of {entry.Reference} timed out. Run the command again to resume it.", exception);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new ModelStoreException(
                $"The download of {entry.Reference} failed: {exception.Message.TrimEnd('.')}. Run the command again to resume it.", exception);
        }

        return present ? DownloadOutcome.Replaced : DownloadOutcome.Downloaded;
    }

    /// <inheritdoc/>
    public void Dispose() => _client.Dispose();

    private static async Task<bool> IsValidAsync(
        string path, ModelEntry entry, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        if (new FileInfo(path).Length != entry.Size)
        {
            return false;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await HashFileAsync(path, hash, progress, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash.GetHashAndReset()) == entry.Sha256;
    }

    private async Task DownloadAsync(
        ModelEntry entry, string path, string partialPath, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long received = await ResumeAsync(partialPath, entry, hash, progress, cancellationToken).ConfigureAwait(false);
        bool tooLarge = false;

        if (received < entry.Size)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, entry.DownloadUri);
            if (received > 0)
            {
                request.Headers.Range = new RangeHeaderValue(received, null);
            }

            using var response = await _client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new ModelStoreException(
                    $"The download of {entry.Reference} failed: the server answered {(int)response.StatusCode} " +
                    $"({response.ReasonPhrase}) for {entry.DownloadUri}.");
            }

            if (received > 0 && response.StatusCode != HttpStatusCode.PartialContent)
            {
                // The server ignored the range and sends the whole file, so the partial download starts again.
                received = 0;
                hash.GetHashAndReset();
            }
            else if (received > 0 && response.Content.Headers.ContentRange?.From is long from && from != received)
            {
                throw new ModelStoreException(
                    $"The server sent {entry.Reference} from byte {from} instead of byte {received}. Run the command again to retry.");
            }

            if (response.Content.Headers.ContentLength is long length && received + length != entry.Size)
            {
                File.Delete(partialPath);
                throw new ModelStoreException(
                    $"The server sends {received + length} bytes for {entry.Reference}, but the catalog expects {entry.Size}: " +
                    $"the file at {entry.DownloadUri} does not match the catalog.");
            }

            progress?.Report(new DownloadProgress(DownloadPhase.Downloading, received, entry.Size));
            var file = new FileStream(
                partialPath, received == 0 ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true);
            await using (file.ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using (body.ConfigureAwait(false))
                {
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
                    try
                    {
                        int read;
                        while ((read = await body.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken).ConfigureAwait(false)) > 0)
                        {
                            if (received + read > entry.Size)
                            {
                                tooLarge = true;
                                break;
                            }

                            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                            hash.AppendData(buffer, 0, read);
                            received += read;
                            progress?.Report(new DownloadProgress(DownloadPhase.Downloading, received, entry.Size));
                        }
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
            }
        }

        if (tooLarge || received != entry.Size)
        {
            File.Delete(partialPath);
            throw new ModelStoreException(
                $"{entry.Reference} does not match the catalog: the server sent {(tooLarge ? "more" : "fewer")} than the " +
                $"{entry.Size} bytes it expects. The download was deleted; run the command again to retry.");
        }

        string actual = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (actual != entry.Sha256)
        {
            File.Delete(partialPath);
            throw new ModelStoreException(
                $"{entry.Reference} does not match the catalog: its SHA-256 is {actual}, but the catalog expects {entry.Sha256}. " +
                "The download was deleted; run the command again to retry.");
        }

        File.Move(partialPath, path, overwrite: true);
    }

    private static async Task<long> ResumeAsync(
        string partialPath, ModelEntry entry, IncrementalHash hash, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var partial = new FileInfo(partialPath);
        if (!partial.Exists)
        {
            return 0;
        }

        if (partial.Length > entry.Size)
        {
            partial.Delete();
            return 0;
        }

        return await HashFileAsync(partialPath, hash, progress, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<long> HashFileAsync(
        string path, IncrementalHash hash, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var file = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using (file.ConfigureAwait(false))
        {
            long total = file.Length;
            long done = 0;
            progress?.Report(new DownloadProgress(DownloadPhase.Verifying, 0, total));
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try
            {
                int read;
                while ((read = await file.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    done += read;
                    progress?.Report(new DownloadProgress(DownloadPhase.Verifying, done, total));
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return done;
        }
    }
}

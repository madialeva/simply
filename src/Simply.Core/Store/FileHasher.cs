using System.Buffers;
using System.Security.Cryptography;

namespace Simply.Core.Store;

/// <summary>
/// Computes the SHA-256 of a file on disk, reporting its progress.
/// </summary>
internal static class FileHasher
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>
    /// Appends the whole content of a file to an incremental hash.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="hash">The hash the content is appended to.</param>
    /// <param name="progress">Receives <see cref="DownloadPhase.Verifying"/> reports, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the computation.</param>
    /// <returns>The bytes read, which are the length of the file.</returns>
    internal static async Task<long> HashAsync(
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

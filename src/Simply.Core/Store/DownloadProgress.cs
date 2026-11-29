namespace Simply.Core.Store;

/// <summary>
/// What <see cref="ModelDownloader"/> is doing when it reports progress.
/// </summary>
public enum DownloadPhase
{
    /// <summary>
    /// Computing the SHA-256 of a file already on disk: the model itself or a partial download to resume.
    /// </summary>
    Verifying,

    /// <summary>
    /// Receiving the file from the server.
    /// </summary>
    Downloading,
}

/// <summary>
/// The progress of <see cref="ModelDownloader.PullAsync"/>.
/// </summary>
/// <remarks>
/// Each phase starts with a report before any byte is processed: <see cref="Completed"/> is <c>0</c> when
/// verifying, and the bytes already on disk when downloading, which are more than <c>0</c> when resuming.
/// </remarks>
/// <param name="Phase">What the downloader is doing.</param>
/// <param name="Completed">The bytes verified or received so far, including those of a resumed download.</param>
/// <param name="Total">The bytes of the file being verified, or of the whole model while downloading.</param>
public readonly record struct DownloadProgress(DownloadPhase Phase, long Completed, long Total);

/// <summary>
/// The result of <see cref="ModelDownloader.PullAsync"/>.
/// </summary>
public enum DownloadOutcome
{
    /// <summary>
    /// The model was already on disk with the size and the SHA-256 of the catalog, so nothing was downloaded.
    /// </summary>
    UpToDate,

    /// <summary>
    /// The model was not on disk and has been downloaded and verified.
    /// </summary>
    Downloaded,

    /// <summary>
    /// The model on disk did not match the catalog, and has been replaced by a verified download.
    /// </summary>
    Replaced,
}

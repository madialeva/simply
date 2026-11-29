namespace Simply.Core.Store;

/// <summary>
/// Whether a model of the catalog is in the models directory, judged by the size of its file only.
/// </summary>
/// <remarks>
/// Checking the SHA-256 of every model would take seconds, so only <c>simply pull</c> does it.
/// </remarks>
public enum ModelState
{
    /// <summary>
    /// Neither the file nor a partial download is in the models directory.
    /// </summary>
    Missing,

    /// <summary>
    /// A partial download is in the models directory, or the file is there with a size that is not the catalog's.
    /// </summary>
    Incomplete,

    /// <summary>
    /// The file is in the models directory with the size of the catalog.
    /// </summary>
    Downloaded,
}

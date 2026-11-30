using System.Security.Cryptography;

namespace Simply.Core.Store;

/// <summary>
/// The models directory: where the models of the catalog are downloaded and found by their reference.
/// </summary>
/// <remarks>
/// <see cref="Locate()"/> finds it in this order:
/// <list type="number">
/// <item>The directory in the <c>SIMPLY_MODELS_DIR</c> environment variable, when it is set.</item>
/// <item><c>artifacts/models/</c> of the clone of the repository that contains the executable, which covers
/// <c>dotnet run</c>, the binaries in <c>artifacts/bin/</c> and the tests.</item>
/// <item><c>artifacts/models/</c> of the clone that contains the current directory.</item>
/// </list>
/// A clone is recognized by its <c>Simply.slnx</c>. The directory is created when the first model is downloaded.
/// </remarks>
public sealed class ModelStore
{
    /// <summary>
    /// The environment variable that sets the models directory, ahead of any clone.
    /// </summary>
    public const string DirectoryVariable = "SIMPLY_MODELS_DIR";

    /// <summary>
    /// The extension added to the name of a file while it is being downloaded.
    /// </summary>
    public const string PartialExtension = ".partial";

    private const string CloneMarker = "Simply.slnx";

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelStore"/> class for a given directory.
    /// </summary>
    /// <param name="directoryPath">The models directory. It does not need to exist yet.</param>
    public ModelStore(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        DirectoryPath = Path.GetFullPath(directoryPath);
    }

    /// <summary>
    /// Gets the full path of the models directory.
    /// </summary>
    public string DirectoryPath { get; }

    /// <summary>
    /// Finds the models directory from <c>SIMPLY_MODELS_DIR</c>, the clone of the executable or the clone of
    /// the current directory.
    /// </summary>
    /// <returns>The models directory.</returns>
    /// <exception cref="ModelStoreException">
    /// The variable is not set and neither the executable nor the current directory is in a clone.
    /// </exception>
    public static ModelStore Locate() => Locate(
        Environment.GetEnvironmentVariable(DirectoryVariable),
        AppContext.BaseDirectory,
        Environment.CurrentDirectory);

    /// <summary>
    /// Gets the path of the file of a model in the models directory, whether or not it is there.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <returns>The full path of its file.</returns>
    public string GetPath(ModelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Path.Combine(DirectoryPath, entry.FileName);
    }

    /// <summary>
    /// Gets the path of the partial download of a model, whether or not it is there.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <returns>The full path of its partial download.</returns>
    public string GetPartialPath(ModelEntry entry) => GetPath(entry) + PartialExtension;

    /// <summary>
    /// Tells whether a model is in the models directory, judged by the size of its file only.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <returns>Its state.</returns>
    public ModelState GetState(ModelEntry entry)
    {
        var file = new FileInfo(GetPath(entry));
        if (file.Exists && file.Length == entry.Size)
        {
            return ModelState.Downloaded;
        }

        return file.Exists || File.Exists(GetPartialPath(entry)) ? ModelState.Incomplete : ModelState.Missing;
    }

    /// <summary>
    /// Checks that a model is in the models directory with the size and the SHA-256 of the catalog.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <param name="progress">Receives the progress of the hash computation, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the verification.</param>
    /// <returns>
    /// <see langword="true"/> if the file matches the catalog; <see langword="false"/> if it is missing or does not match.
    /// </returns>
    /// <remarks>
    /// Only a file with the size of the catalog is read, so a file with any other size is rejected at once.
    /// </remarks>
    public async Task<bool> VerifyAsync(
        ModelEntry entry, IProgress<DownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (GetState(entry) != ModelState.Downloaded)
        {
            return false;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await FileHasher.HashAsync(GetPath(entry), hash, progress, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash.GetHashAndReset()) == entry.Sha256;
    }

    /// <summary>
    /// Gets the path of a model that has been downloaded.
    /// </summary>
    /// <param name="entry">The model.</param>
    /// <returns>The full path of its file.</returns>
    /// <exception cref="ModelStoreException">
    /// The model is not downloaded. The message says how to obtain it: the <c>simply pull</c> command that downloads
    /// it or, for a derived model, the script that generates it.
    /// </exception>
    public string GetDownloadedPath(ModelEntry entry)
    {
        if (GetState(entry) != ModelState.Downloaded)
        {
            throw new ModelStoreException(
                $"{entry.Reference} is not in {DirectoryPath}. {entry.HowToObtain}");
        }

        return GetPath(entry);
    }

    /// <summary>
    /// Gets the path of a model of the default catalog that has been downloaded.
    /// </summary>
    /// <param name="reference">The reference of the model, such as <c>qwen2.5-0.5b-instruct:f16</c>.</param>
    /// <returns>The full path of its file.</returns>
    /// <exception cref="ModelStoreException">
    /// The catalog does not have the model, or the model is not downloaded. The message says how to fix it.
    /// </exception>
    public string GetDownloadedPath(string reference) => GetDownloadedPath(ModelCatalog.Default.Find(reference));

    /// <summary>
    /// Finds the models directory from explicit inputs, so that tests can use temporary directories.
    /// </summary>
    /// <param name="configuredDirectory">The value of <c>SIMPLY_MODELS_DIR</c>, or <see langword="null"/>.</param>
    /// <param name="executableDirectory">The directory of the executable.</param>
    /// <param name="currentDirectory">The current directory, against which a relative variable is resolved.</param>
    /// <returns>The models directory.</returns>
    /// <exception cref="ModelStoreException">No directory is configured and no clone is found.</exception>
    internal static ModelStore Locate(string? configuredDirectory, string executableDirectory, string currentDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
        {
            return new ModelStore(Path.GetFullPath(configuredDirectory, currentDirectory));
        }

        string clone = FindClone(executableDirectory) ?? FindClone(currentDirectory)
            ?? throw new ModelStoreException(
                "Cannot find the models directory: simply is not running from a clone of its repository. " +
                $"Run it from a clone, which keeps the models in artifacts/models/, or set {DirectoryVariable} to a directory for them.");

        return new ModelStore(Path.Combine(clone, "artifacts", "models"));
    }

    private static string? FindClone(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, CloneMarker)))
            {
                return directory.FullName;
            }
        }

        return null;
    }
}

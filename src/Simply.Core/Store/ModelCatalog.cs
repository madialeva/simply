using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Simply.Core.Store;

/// <summary>
/// The catalog of reference models: every model Simply works with, pinned to its origin, a size and a SHA-256.
/// Most are downloaded from a pinned revision; the derived ones are generated from another model of the catalog.
/// </summary>
/// <remarks>
/// The catalog ships inside the assembly as <c>Store/catalog.json</c>, so the tool and the tests read
/// exactly the same one. Adding a model means editing that file and building again.
/// </remarks>
public sealed partial class ModelCatalog
{
    private const string ResourceName = "Simply.Core.Store.catalog.json";

    private static readonly Lazy<ModelCatalog> _default = new(LoadEmbedded);

    private ModelCatalog(IReadOnlyList<ModelEntry> models) => Models = models;

    /// <summary>
    /// Gets the catalog embedded in the assembly.
    /// </summary>
    public static ModelCatalog Default => _default.Value;

    /// <summary>
    /// Gets the models of the catalog, in the order they are listed.
    /// </summary>
    public IReadOnlyList<ModelEntry> Models { get; }

    /// <summary>
    /// Loads and validates a catalog.
    /// </summary>
    /// <param name="utf8Json">The catalog, as UTF-8 JSON.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">
    /// The JSON is malformed, an entry is not well formed, two entries share a reference, or a derived model does
    /// not derive from a model of the catalog that is downloaded.
    /// </exception>
    public static ModelCatalog Load(Stream utf8Json)
    {
        ArgumentNullException.ThrowIfNull(utf8Json);

        CatalogDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(utf8Json, CatalogJsonContext.Default.CatalogDocument);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The model catalog is not valid: {exception.Message}", exception);
        }

        if (document is null)
        {
            throw new InvalidDataException("The model catalog is empty.");
        }

        var references = new HashSet<ModelReference>();
        foreach (var entry in document.Models)
        {
            Validate(entry);
            if (!references.Add(entry.Reference))
            {
                throw new InvalidDataException($"The model catalog lists {entry.Reference} more than once.");
            }
        }

        foreach (var entry in document.Models.Where(model => model.IsDerived))
        {
            var origin = document.Models.FirstOrDefault(model => model.Reference.ToString() == entry.DerivedFrom);
            if (origin is null || origin.IsDerived)
            {
                throw new InvalidDataException(
                    $"The model catalog entry {entry.Reference} is not valid: it derives from {entry.DerivedFrom}, " +
                    $"{(origin is null ? "which is not in the catalog" : "which is derived too")}.");
            }
        }

        return new ModelCatalog([.. document.Models]);
    }

    /// <summary>
    /// Gets the tags of a model, in the order they are listed.
    /// </summary>
    /// <param name="name">The name of the model.</param>
    /// <returns>Its tags, or an empty list if the catalog has no model with that name.</returns>
    public IReadOnlyList<string> GetTags(string name) =>
        [.. Models.Where(entry => entry.Name == name).Select(entry => entry.Tag)];

    /// <summary>
    /// Looks up a model by its reference.
    /// </summary>
    /// <param name="reference">The reference of the model.</param>
    /// <param name="entry">The model, when the catalog has it.</param>
    /// <returns><see langword="true"/> if the catalog has the model; otherwise, <see langword="false"/>.</returns>
    public bool TryFind(ModelReference reference, [NotNullWhen(true)] out ModelEntry? entry)
    {
        entry = Models.FirstOrDefault(model => model.Reference == reference);
        return entry is not null;
    }

    /// <summary>
    /// Looks up a model by its reference, written as <c>&lt;name&gt;:&lt;tag&gt;</c>.
    /// </summary>
    /// <param name="reference">The reference of the model, such as <c>qwen2.5-0.5b-instruct:q4_0</c>.</param>
    /// <returns>The model.</returns>
    /// <exception cref="ModelStoreException">
    /// The reference is not valid or the catalog does not have it. The message lists the tags of the model,
    /// or the models of the catalog when the name is unknown.
    /// </exception>
    public ModelEntry Find(string reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        if (!ModelReference.TryParse(reference, out var parsed))
        {
            var tagsOfName = GetTags(reference);
            if (tagsOfName.Count > 0)
            {
                throw new ModelStoreException(
                    $"'{reference}' has no tag. Use {reference}:<tag>, with one of these tags: {string.Join(", ", tagsOfName)}.");
            }

            throw new ModelStoreException(
                $"'{reference}' is not a valid model reference: use <name>:<tag>, with {ModelReference.AllowedCharacters}.");
        }

        if (TryFind(parsed, out var entry))
        {
            return entry;
        }

        var tags = GetTags(parsed.Name);
        if (tags.Count > 0)
        {
            throw new ModelStoreException(
                $"{parsed} is not in the catalog. The tags of {parsed.Name} are: {string.Join(", ", tags)}.");
        }

        var names = Models.Select(model => model.Name).Distinct();
        throw new ModelStoreException(
            $"{parsed} is not in the catalog. Its models are: {string.Join(", ", names)}. Run 'simply list' to see their tags.");
    }

    private static ModelCatalog LoadEmbedded()
    {
        using var stream = typeof(ModelCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        return Load(stream);
    }

    private static void Validate(ModelEntry entry)
    {
        string? problem =
            !ModelReference.IsValidPart(entry.Name) ? $"its name '{entry.Name}' is not valid" :
            !ModelReference.IsValidPart(entry.Tag) ? $"its tag '{entry.Tag}' is not valid" :
            entry.IsDerived == (entry.Repository is not null || entry.Revision is not null)
                ? "it needs one origin: either a repository and a revision, or the model it is derived from" :
            entry.IsDerived && !ModelReference.TryParse(entry.DerivedFrom, out _)
                ? $"the model it is derived from, '{entry.DerivedFrom}', is not a <name>:<tag> reference" :
            !entry.IsDerived && !RepositoryPattern().IsMatch(entry.Repository ?? string.Empty)
                ? $"its repository '{entry.Repository}' is not <owner>/<name>" :
            !entry.IsDerived && !RevisionPattern().IsMatch(entry.Revision ?? string.Empty)
                ? "its revision is not 40 lowercase hexadecimal digits" :
            !FileNamePattern().IsMatch(entry.FileName) ? $"its file '{entry.FileName}' is not a plain file name" :
            entry.Size <= 0 ? "its size is not positive" :
            !Sha256Pattern().IsMatch(entry.Sha256) ? "its SHA-256 is not 64 lowercase hexadecimal digits" :
            null;

        if (problem is not null)
        {
            throw new InvalidDataException($"The model catalog entry {entry.Name}:{entry.Tag} is not valid: {problem}.");
        }
    }

    [GeneratedRegex(@"^[0-9a-f]{40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RevisionPattern();

    [GeneratedRegex(@"^[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*/[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex RepositoryPattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex FileNamePattern();
}

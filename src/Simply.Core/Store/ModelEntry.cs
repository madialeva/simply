using System.Text.Json.Serialization;

namespace Simply.Core.Store;

/// <summary>
/// A model of the catalog: the exact file it must be, and where it comes from.
/// </summary>
/// <remarks>
/// A model comes either from a Hugging Face repository, at a pinned revision, or from another model of the
/// catalog, which the reference oracle (llama.cpp) converts. <c>simply pull</c> downloads the first kind and
/// only verifies the second, which <see cref="DeriveScript"/> generates.
/// </remarks>
/// <param name="Name">The name of the model, such as <c>qwen2.5-0.5b-instruct</c>.</param>
/// <param name="Tag">The type of its weights, with its GGML name, such as <c>q4_0</c>.</param>
/// <param name="FileName">The name of the file, both in its origin and in the models directory.</param>
/// <param name="Size">The size of the file in bytes.</param>
/// <param name="Sha256">The SHA-256 of the file, as 64 lowercase hexadecimal digits.</param>
/// <param name="Repository">
/// The Hugging Face repository the file is downloaded from, such as <c>Qwen/Qwen2.5-0.5B-Instruct-GGUF</c>,
/// or <see langword="null"/> for a derived model.
/// </param>
/// <param name="Revision">
/// The commit of the repository the file is downloaded from, as 40 hexadecimal digits, or <see langword="null"/>
/// for a derived model.
/// </param>
/// <param name="DerivedFrom">
/// The reference of the model of the catalog this one is generated from, such as
/// <c>qwen2.5-0.5b-instruct:f16</c>, or <see langword="null"/> for a model that is downloaded.
/// </param>
public sealed record ModelEntry(
    string Name,
    string Tag,
    [property: JsonPropertyName("file")] string FileName,
    long Size,
    string Sha256,
    string? Repository = null,
    string? Revision = null,
    string? DerivedFrom = null)
{
    /// <summary>
    /// The script of the repository that generates the derived models with llama.cpp.
    /// </summary>
    public const string DeriveScript = "eng/llama.cpp/derive-models.sh";

    /// <summary>
    /// Gets the reference that names this model, as <c>&lt;name&gt;:&lt;tag&gt;</c>.
    /// </summary>
    [JsonIgnore]
    public ModelReference Reference => new(Name, Tag);

    /// <summary>
    /// Gets a value indicating whether the model is generated from another model of the catalog instead of
    /// downloaded.
    /// </summary>
    [JsonIgnore]
    public bool IsDerived => DerivedFrom is not null;

    /// <summary>
    /// Gets the address the file is downloaded from, at the pinned revision, or <see langword="null"/> for a
    /// derived model.
    /// </summary>
    [JsonIgnore]
    public Uri? DownloadUri => IsDerived ? null : new($"https://huggingface.co/{Repository}/resolve/{Revision}/{FileName}");

    /// <summary>
    /// Gets a sentence that explains how to obtain the model: the <c>simply pull</c> command that downloads it,
    /// or, for a derived model, where it comes from and the script that generates it.
    /// </summary>
    [JsonIgnore]
    public string HowToObtain => IsDerived
        ? $"It is derived from {DerivedFrom} with llama.cpp: generate it with {DeriveScript}."
        : $"Run 'simply pull {Reference}' to download it.";
}

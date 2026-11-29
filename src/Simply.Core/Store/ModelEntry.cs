using System.Text.Json.Serialization;

namespace Simply.Core.Store;

/// <summary>
/// A model of the catalog: where it is published and the exact file it must be.
/// </summary>
/// <param name="Name">The name of the model, such as <c>qwen2.5-0.5b-instruct</c>.</param>
/// <param name="Tag">The type of its weights, with its GGML name, such as <c>q4_0</c>.</param>
/// <param name="Repository">The Hugging Face repository, such as <c>Qwen/Qwen2.5-0.5B-Instruct-GGUF</c>.</param>
/// <param name="Revision">The commit of the repository the file is downloaded from, as 40 hexadecimal digits.</param>
/// <param name="FileName">The name of the file, both in the repository and in the models directory.</param>
/// <param name="Size">The size of the file in bytes.</param>
/// <param name="Sha256">The SHA-256 of the file, as 64 lowercase hexadecimal digits.</param>
public sealed record ModelEntry(
    string Name,
    string Tag,
    string Repository,
    string Revision,
    [property: JsonPropertyName("file")] string FileName,
    long Size,
    string Sha256)
{
    /// <summary>
    /// Gets the reference that names this model, as <c>&lt;name&gt;:&lt;tag&gt;</c>.
    /// </summary>
    [JsonIgnore]
    public ModelReference Reference => new(Name, Tag);

    /// <summary>
    /// Gets the address the file is downloaded from, at the pinned revision.
    /// </summary>
    [JsonIgnore]
    public Uri DownloadUri => new($"https://huggingface.co/{Repository}/resolve/{Revision}/{FileName}");
}

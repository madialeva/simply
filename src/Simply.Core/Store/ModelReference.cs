using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Simply.Core.Store;

/// <summary>
/// Names a model of the catalog as <c>&lt;name&gt;:&lt;tag&gt;</c>, such as <c>qwen2.5-0.5b-instruct:q4_0</c>.
/// </summary>
/// <remarks>
/// The name identifies the model and the tag the type of its weights, with its GGML name
/// (<c>f32</c>, <c>f16</c>, <c>q8_0</c>, <c>q4_0</c>). Both are required and use only lowercase
/// letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, starting with a letter or a digit.
/// </remarks>
public readonly partial record struct ModelReference
{
    /// <summary>
    /// Describes the characters a name or a tag may use, for error messages.
    /// </summary>
    public const string AllowedCharacters = "lowercase letters, digits, '.', '_' and '-', starting with a letter or a digit";

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelReference"/> struct.
    /// </summary>
    /// <param name="name">The name of the model.</param>
    /// <param name="tag">The tag that selects the type of its weights.</param>
    /// <exception cref="ArgumentException">The name or the tag uses characters that are not allowed.</exception>
    public ModelReference(string name, string tag)
    {
        if (!IsValidPart(name))
        {
            throw new ArgumentException($"'{name}' is not a valid model name: use {AllowedCharacters}.", nameof(name));
        }

        if (!IsValidPart(tag))
        {
            throw new ArgumentException($"'{tag}' is not a valid model tag: use {AllowedCharacters}.", nameof(tag));
        }

        Name = name;
        Tag = tag;
    }

    /// <summary>
    /// Gets the name of the model, such as <c>qwen2.5-0.5b-instruct</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the tag that selects the type of the weights, such as <c>q4_0</c>.
    /// </summary>
    public string Tag { get; }

    /// <summary>
    /// Parses a reference written as <c>&lt;name&gt;:&lt;tag&gt;</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="FormatException">The text has no tag, or uses characters that are not allowed.</exception>
    public static ModelReference Parse(string text) =>
        TryParse(text, out var reference)
            ? reference
            : throw new FormatException($"'{text}' is not a valid model reference: use <name>:<tag>, with {AllowedCharacters}.");

    /// <summary>
    /// Tries to parse a reference written as <c>&lt;name&gt;:&lt;tag&gt;</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="reference">The reference, when the text is valid.</param>
    /// <returns><see langword="true"/> if the text is a valid reference; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out ModelReference reference)
    {
        reference = default;
        if (text is null)
        {
            return false;
        }

        int colon = text.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return false;
        }

        string name = text[..colon];
        string tag = text[(colon + 1)..];
        if (!IsValidPart(name) || !IsValidPart(tag))
        {
            return false;
        }

        reference = new ModelReference(name, tag);
        return true;
    }

    /// <summary>
    /// Determines whether a name or a tag uses only the allowed characters.
    /// </summary>
    /// <param name="part">The name or the tag.</param>
    /// <returns><see langword="true"/> if it is valid; otherwise, <see langword="false"/>.</returns>
    public static bool IsValidPart([NotNullWhen(true)] string? part) => part is not null && PartPattern().IsMatch(part);

    /// <inheritdoc/>
    public override string ToString() => $"{Name}:{Tag}";

    // \z rather than $, which would also accept a trailing newline.
    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PartPattern();
}

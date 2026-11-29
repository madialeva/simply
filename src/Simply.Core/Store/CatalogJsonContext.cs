using System.Text.Json.Serialization;

namespace Simply.Core.Store;

/// <summary>
/// The root of <c>catalog.json</c>.
/// </summary>
/// <param name="Models">The models of the catalog.</param>
internal sealed record CatalogDocument(IReadOnlyList<ModelEntry> Models);

/// <summary>
/// Reads the catalog with code generated at build time, without reflection. Unknown or missing
/// properties, and null values, are errors.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(CatalogDocument))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;

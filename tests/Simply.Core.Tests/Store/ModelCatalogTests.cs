using System.Text;
using Simply.Core.Store;

namespace Simply.Core.Tests.Store;

public class ModelCatalogTests
{
    [Fact]
    public void Default_ListsTheReferenceModels()
    {
        var references = ModelCatalog.Default.Models.Select(model => model.Reference.ToString());

        Assert.Equal(
            ["qwen2.5-0.5b-instruct:f16", "qwen2.5-0.5b-instruct:q8_0", "qwen2.5-0.5b-instruct:q4_0", "stories260k:f32"],
            references);
    }

    [Fact]
    public void Default_EntriesAreWellFormed()
    {
        var models = ModelCatalog.Default.Models;

        Assert.All(models, model =>
        {
            Assert.Matches("^[0-9a-f]{40}$", model.Revision);
            Assert.Matches("^[0-9a-f]{64}$", model.Sha256);
            Assert.True(model.Size > 0);
        });
        Assert.Equal(models.Count, models.Select(model => model.Reference).Distinct().Count());
    }

    [Fact]
    public void DownloadUri_PinsTheRevision()
    {
        var model = ModelCatalog.Default.Find("stories260k:f32");

        Assert.Equal(
            "https://huggingface.co/ggml-org/test-model-stories260K/resolve/479896ec924af6d40fd419ab8f4d1eb2101de00d/stories260K-f32.gguf",
            model.DownloadUri.ToString());
    }

    [Fact]
    public void Load_ValidCatalog_ReturnsItsEntries()
    {
        var catalog = Load(Entry());

        var model = Assert.Single(catalog.Models);
        Assert.Equal(new ModelEntry("tiny", "f32", "owner/repo", new string('a', 40), "tiny-f32.gguf", 1024, new string('b', 64)), model);
    }

    [Theory]
    [InlineData("revision", "\"abc\"")]
    [InlineData("revision", "\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"")]
    [InlineData("sha256", "\"bbbb\"")]
    [InlineData("size", "0")]
    [InlineData("size", "-1")]
    [InlineData("name", "\"Tiny\"")]
    [InlineData("tag", "\"f 32\"")]
    [InlineData("repository", "\"repo\"")]
    [InlineData("file", "\"../tiny.gguf\"")]
    [InlineData("file", "\"sub/tiny.gguf\"")]
    [InlineData("name", "null")]
    public void Load_MalformedEntry_Throws(string property, string value)
    {
        Assert.Throws<InvalidDataException>(() => Load(Entry((property, value))));
    }

    [Fact]
    public void Load_MissingProperty_Throws()
    {
        string json = """{ "models": [ { "name": "tiny", "tag": "f32" } ] }""";

        Assert.Throws<InvalidDataException>(() => ModelCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json))));
    }

    [Fact]
    public void Load_UnknownProperty_Throws()
    {
        Assert.Throws<InvalidDataException>(() => Load(Entry(("license", "\"MIT\""))));
    }

    [Fact]
    public void Load_RepeatedReference_Throws()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Load(Entry(), Entry()));

        Assert.Contains("tiny:f32", exception.Message, StringComparison.Ordinal);
    }

    private static ModelCatalog Load(params string[] entries)
    {
        string json = $$"""{ "models": [ {{string.Join(", ", entries)}} ] }""";
        return ModelCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));
    }

    private static string Entry(params (string Property, string Value)[] overrides)
    {
        var properties = new Dictionary<string, string>
        {
            ["name"] = "\"tiny\"",
            ["tag"] = "\"f32\"",
            ["repository"] = "\"owner/repo\"",
            ["revision"] = $"\"{new string('a', 40)}\"",
            ["file"] = "\"tiny-f32.gguf\"",
            ["size"] = "1024",
            ["sha256"] = $"\"{new string('b', 64)}\"",
        };
        foreach (var (property, value) in overrides)
        {
            properties[property] = value;
        }

        return "{ " + string.Join(", ", properties.Select(pair => $"\"{pair.Key}\": {pair.Value}")) + " }";
    }
}

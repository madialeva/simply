using Simply.Core.Store;

namespace Simply.Core.Tests.Store;

public class ModelReferenceTests
{
    [Theory]
    [InlineData("qwen2.5-0.5b-instruct:q4_0", "qwen2.5-0.5b-instruct", "q4_0")]
    [InlineData("stories260k:f32", "stories260k", "f32")]
    public void Parse_ValidReference_SplitsNameAndTag(string text, string name, string tag)
    {
        var reference = ModelReference.Parse(text);

        Assert.Equal(name, reference.Name);
        Assert.Equal(tag, reference.Tag);
        Assert.Equal(text, reference.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("stories260k")]
    [InlineData("stories260k:")]
    [InlineData(":f32")]
    [InlineData("Stories260K:f32")]
    [InlineData("stories260k:F32")]
    [InlineData("stories 260k:f32")]
    [InlineData("stories260k:f32:extra")]
    [InlineData("../stories260k:f32")]
    [InlineData("-stories260k:f32")]
    [InlineData("stories260k:f32\n")]
    public void TryParse_InvalidReference_ReturnsFalse(string text)
    {
        Assert.False(ModelReference.TryParse(text, out _));
        Assert.Throws<FormatException>(() => ModelReference.Parse(text));
    }

    [Fact]
    public void Find_KnownReference_ReturnsItsEntry()
    {
        var model = ModelCatalog.Default.Find("qwen2.5-0.5b-instruct:q4_0");

        Assert.Equal("qwen2.5-0.5b-instruct-q4_0.gguf", model.FileName);
    }

    [Fact]
    public void Find_UnknownTag_ListsTheTagsOfTheModel()
    {
        var exception = Assert.Throws<ModelStoreException>(() => ModelCatalog.Default.Find("qwen2.5-0.5b-instruct:q2_k"));

        Assert.Contains("q2_k", exception.Message, StringComparison.Ordinal);
        Assert.Contains("f32, f16, q8_0, q4_0", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_MissingTag_ListsTheTagsOfTheModel()
    {
        var exception = Assert.Throws<ModelStoreException>(() => ModelCatalog.Default.Find("qwen2.5-0.5b-instruct"));

        Assert.Contains("no tag", exception.Message, StringComparison.Ordinal);
        Assert.Contains("f32, f16, q8_0, q4_0", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_UnknownName_ListsTheModels()
    {
        var exception = Assert.Throws<ModelStoreException>(() => ModelCatalog.Default.Find("llama:f16"));

        Assert.Contains("qwen2.5-0.5b-instruct, stories260k", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_InvalidCharacters_ExplainsTheFormat()
    {
        var exception = Assert.Throws<ModelStoreException>(() => ModelCatalog.Default.Find("Qwen:F16"));

        Assert.Contains("<name>:<tag>", exception.Message, StringComparison.Ordinal);
    }
}

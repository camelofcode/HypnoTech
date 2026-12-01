using HypnoTech.Common.Extensions;
using Xunit;

namespace HypnoTech.Common.UnitTests;

public sealed class HtmlExtensionsTests
{
    [Theory]
    [InlineData("https://example.test/", "/Images/article.png")]
    [InlineData("https://example.test", "/Images/article.png")]
    [InlineData("https://example.test/", "Images/article.png")]
    [InlineData("https://example.test", "Images/article.png")]
    public void GetFirstImage_joins_the_canonical_url_and_relative_path_with_one_slash(
        string baseUrl,
        string imagePath)
    {
        var html = $"<p><img src=\"{imagePath}\" /></p>";

        var result = html.GetFirstImage(baseUrl);

        Assert.Equal("https://example.test/Images/article.png", result);
    }

    [Fact]
    public void GetFirstImage_preserves_an_absolute_image_url()
    {
        const string html = "<img src=\"https://cdn.example.test/article.png\" />";

        var result = html.GetFirstImage("https://example.test/");

        Assert.Equal("https://cdn.example.test/article.png", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void GetFirstImage_preserves_relative_paths_without_a_base_url(string baseUrl)
    {
        Assert.Equal("Images/photo.png", "<img src=\"Images/photo.png\" />".GetFirstImage(baseUrl));
        Assert.Equal("/img/logo.png", "<p>No image</p>".GetFirstImage(baseUrl));
    }

    [Theory]
    [InlineData("https://example.test/")]
    [InlineData("https://example.test")]
    public void GetFirstImage_uses_a_single_slash_for_the_fallback_logo(string baseUrl)
    {
        var result = "<p>No image</p>".GetFirstImage(baseUrl);

        Assert.Equal("https://example.test/img/logo.png", result);
    }
}

using PhotoLab.Services;
using SixLabors.ImageSharp.PixelFormats;

namespace PhotoLab.Tests;

public class LocalTaggingServiceTests
{
    private readonly LocalTaggingService _tagger = new();

    [Fact]
    public void GetTags_RedLandscape_ContainsExpectedTags()
    {
        var data = TestImages.Solid(120, 60, new Rgba32(220, 20, 20, 255));

        var tags = _tagger.GetTags(data);

        Assert.Contains("landscape", tags);
        Assert.Contains("red", tags);
        Assert.Contains("low-res", tags);
    }

    [Fact]
    public void GetTags_DarkGrayPortrait_ContainsExpectedTags()
    {
        var data = TestImages.Solid(50, 100, new Rgba32(20, 20, 20, 255));

        var tags = _tagger.GetTags(data);

        Assert.Contains("portrait", tags);
        Assert.Contains("dark", tags);
        Assert.Contains("gray", tags);
    }
}

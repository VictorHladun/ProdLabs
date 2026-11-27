using PhotoLab.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace PhotoLab.Tests;

public class ImageProcessorTests
{
    private readonly ImageProcessor _processor = new();

    [Theory]
    [InlineData("none")]
    [InlineData("grayscale")]
    [InlineData("sepia")]
    [InlineData("invert")]
    [InlineData("blur")]
    public void Process_ReturnsFullImageAndThumbnail(string filter)
    {
        var data = TestImages.Solid(120, 80, new Rgba32(200, 40, 40, 255));

        var result = _processor.Process(data, filter);

        Assert.NotEmpty(result.Full);
        Assert.NotEmpty(result.Thumbnail);
    }

    [Fact]
    public void Process_Grayscale_ProducesEqualChannels()
    {
        var data = TestImages.Solid(40, 40, new Rgba32(200, 40, 40, 255));

        var result = _processor.Process(data, "grayscale");

        using var image = Image.Load<Rgba32>(result.Full);
        var p = image[10, 10];
        Assert.InRange(Math.Abs(p.R - p.G), 0, 3);
        Assert.InRange(Math.Abs(p.G - p.B), 0, 3);
    }

    [Fact]
    public void Process_Invert_FlipsChannels()
    {
        var data = TestImages.Solid(40, 40, new Rgba32(255, 0, 0, 255));

        var result = _processor.Process(data, "invert");

        using var image = Image.Load<Rgba32>(result.Full);
        var p = image[10, 10];
        Assert.True(p.R < 60, $"R was {p.R}");
        Assert.True(p.G > 180, $"G was {p.G}");
    }

    [Fact]
    public void Process_LargeImage_ThumbnailIsNotLargerThan256()
    {
        var data = TestImages.Solid(600, 300, new Rgba32(10, 10, 10, 255));

        var result = _processor.Process(data, "none");

        using var thumb = Image.Load(result.Thumbnail);
        Assert.True(thumb.Width <= 256 && thumb.Height <= 256);
    }

    [Fact]
    public void Process_UnknownFilter_Throws()
    {
        var data = TestImages.Solid(10, 10, new Rgba32(1, 2, 3, 255));

        Assert.Throws<ArgumentOutOfRangeException>(() => _processor.Process(data, "does-not-exist"));
    }
}

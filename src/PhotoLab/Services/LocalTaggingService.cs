using PhotoLab.Telemetry;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace PhotoLab.Services;

/// <summary>Simple local "AI": tags by orientation, brightness, dominant colour and resolution.</summary>
public class LocalTaggingService : ITaggingService
{
    public IReadOnlyList<string> GetTags(byte[] data)
    {
        using var activity = Tracing.Source.StartActivity("Tagging.GetTags");

        // FLAW: the image is decoded a second time (the processor already did it) and scanned per pixel
        using var image = Image.Load<Rgba32>(data);

        long r = 0, g = 0, b = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var p = image[x, y];
                r += p.R;
                g += p.G;
                b += p.B;
            }
        }

        var count = (long)image.Width * image.Height;
        var avgR = r / count;
        var avgG = g / count;
        var avgB = b / count;

        var tags = new List<string>
        {
            image.Width > image.Height ? "landscape" : image.Width < image.Height ? "portrait" : "square",
            count >= 2_000_000 ? "high-res" : "low-res"
        };

        var brightness = (avgR + avgG + avgB) / 3;
        tags.Add(brightness < 85 ? "dark" : brightness > 170 ? "bright" : "midtone");

        var max = Math.Max(avgR, Math.Max(avgG, avgB));
        var min = Math.Min(avgR, Math.Min(avgG, avgB));
        if (max - min < 25)
        {
            tags.Add("gray");
        }
        else if (max == avgR)
        {
            tags.Add("red");
        }
        else if (max == avgG)
        {
            tags.Add("green");
        }
        else
        {
            tags.Add("blue");
        }

        return tags;
    }
}

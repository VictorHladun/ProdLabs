using PhotoLab.Models;
using PhotoLab.Telemetry;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace PhotoLab.Services;

/// <summary>
/// Deliberately inefficient image processing (Lab 1: profiling and Sonar targets).
/// See README.md, section "Intentional flaws".
/// </summary>
public class ImageProcessor : IImageProcessor
{
    private const int ThumbSize = 256;
    private const int BlurRadius = 4;

    public ProcessedResult Process(byte[] data, string filter)
    {
        using var activity = Tracing.Source.StartActivity("ImageProcessor.Process");
        activity?.SetTag("photo.filter", filter);
        activity?.SetTag("photo.bytes", data.Length);

        var started = DateTime.UtcNow; // FLAW: unused variable (code smell)

        using var image = Image.Load<Rgba32>(data);

        switch (filter)
        {
            case "none":
                break;
            case "grayscale":
                ApplyGrayscale(image);
                break;
            case "sepia":
                ApplySepia(image);
                break;
            case "invert":
                ApplyInvert(image);
                break;
            case "blur":
                ApplyBlur(image);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(filter), filter, "Unknown filter");
        }

        // var oldThumb = image.Clone(c => c.Resize(128, 128)); // FLAW: commented-out code

        var full = Encode(image);
        using var thumb = image.Clone(c => c.Resize(new ResizeOptions
        {
            Size = new Size(ThumbSize, ThumbSize),
            Mode = ResizeMode.Max
        }));

        return new ProcessedResult(full, Encode(thumb));
    }

    // FLAW: the three methods below are near-duplicates (Sonar: duplicated blocks)
    // and use the slow per-pixel indexer instead of ProcessPixelRows / Mutate().

    private static void ApplyGrayscale(Image<Rgba32> image)
    {
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var p = image[x, y];
                var g = (byte)(p.R * 0.299 + p.G * 0.587 + p.B * 0.114);
                image[x, y] = new Rgba32(g, g, g, p.A);
            }
        }
    }

    private static void ApplySepia(Image<Rgba32> image)
    {
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var p = image[x, y];
                var r = (byte)Math.Min(255, p.R * 0.393 + p.G * 0.769 + p.B * 0.189);
                var g = (byte)Math.Min(255, p.R * 0.349 + p.G * 0.686 + p.B * 0.168);
                var b = (byte)Math.Min(255, p.R * 0.272 + p.G * 0.534 + p.B * 0.131);
                image[x, y] = new Rgba32(r, g, b, p.A);
            }
        }
    }

    private static void ApplyInvert(Image<Rgba32> image)
    {
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var p = image[x, y];
                image[x, y] = new Rgba32((byte)(255 - p.R), (byte)(255 - p.G), (byte)(255 - p.B), p.A);
            }
        }
    }

    /// <summary>
    /// FLAW (main CPU hot spot): naive box blur, O((w*h) * r^2), allocates a List
    /// and runs three LINQ passes for every single pixel.
    /// </summary>
    private static void ApplyBlur(Image<Rgba32> image)
    {
        using var source = image.Clone();

        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var neighbours = new List<Rgba32>();
                for (var dy = -BlurRadius; dy <= BlurRadius; dy++)
                {
                    for (var dx = -BlurRadius; dx <= BlurRadius; dx++)
                    {
                        var nx = Math.Clamp(x + dx, 0, image.Width - 1);
                        var ny = Math.Clamp(y + dy, 0, image.Height - 1);
                        neighbours.Add(source[nx, ny]);
                    }
                }

                image[x, y] = new Rgba32(
                    (byte)neighbours.Average(p => p.R),
                    (byte)neighbours.Average(p => p.G),
                    (byte)neighbours.Average(p => p.B),
                    source[x, y].A);
            }
        }
    }

    private static byte[] Encode(Image image)
    {
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray(); // extra copy of the whole buffer
    }
}

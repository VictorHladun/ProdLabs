using PhotoLab.Models;

namespace PhotoLab.Services;

public interface IImageProcessor
{
    ProcessedResult Process(byte[] data, string filter);
}

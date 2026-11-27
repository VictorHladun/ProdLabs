namespace PhotoLab.Services;

/// <summary>Image tagging. Lab 2: Rekognition / Azure AI Vision / Cloud Vision implementations.</summary>
public interface ITaggingService
{
    IReadOnlyList<string> GetTags(byte[] data);
}

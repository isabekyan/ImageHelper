namespace Isabekyan.ImageHelper;

/// <summary>
/// Format in which a processed image is encoded.
/// </summary>
public enum ImageFileFormat
{
    Jpeg,
    Png,
    Bmp,
    Gif
}

public static class ImageFileFormats
{
    /// <summary>
    /// Maps a file extension with the leading dot (<c>.jpg</c>, <c>.jpeg</c>, <c>.png</c>, <c>.bmp</c>, <c>.gif</c>;
    /// case-insensitive) to its image format.
    /// </summary>
    /// <returns><see langword="false"/> when the extension is not a supported image format.</returns>
    public static bool TryFromExtension(string? extension, out ImageFileFormat format)
    {
        ImageFileFormat? result = extension?.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => ImageFileFormat.Jpeg,
            ".png" => ImageFileFormat.Png,
            ".bmp" => ImageFileFormat.Bmp,
            ".gif" => ImageFileFormat.Gif,
            _ => null
        };

        format = result.GetValueOrDefault();
        return result.HasValue;
    }
}

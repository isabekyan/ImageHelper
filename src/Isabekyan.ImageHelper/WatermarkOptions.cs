namespace Isabekyan.ImageHelper;

/// <summary>
/// Parameters of <see cref="ImageProcessor.ApplyWatermarkAsync"/>.
/// </summary>
public sealed record WatermarkOptions
{
    /// <summary>
    /// Text drawn in the top-left corner. Line breaks are kept; the text is not wrapped.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Text color: <c>#RRGGBB</c> or <c>#RRGGBBAA</c>, see <see cref="ImageProcessor.IsValidHexColor"/>.
    /// </summary>
    public required string HexColor { get; init; }

    /// <summary>
    /// Font size relative to the image: <c>sqrt(width * height) * FontSizeCoefficient</c>. Must be positive.
    /// </summary>
    public required double FontSizeCoefficient { get; init; }

    public required ImageFileFormat OutputFormat { get; init; }
}

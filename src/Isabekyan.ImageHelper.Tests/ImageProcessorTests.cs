using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Isabekyan.ImageHelper.Tests;

public class ImageProcessorTests
{
    private static readonly Rgba32 White = new(255, 255, 255);

    [Theory]
    [InlineData(".jpg", ImageFileFormat.Jpeg)]
    [InlineData(".JPEG", ImageFileFormat.Jpeg)]
    [InlineData(".png", ImageFileFormat.Png)]
    [InlineData(".Bmp", ImageFileFormat.Bmp)]
    [InlineData(".gif", ImageFileFormat.Gif)]
    public void TryFromExtension_SupportedExtension_ReturnsFormat(string extension, ImageFileFormat expected)
    {
        Assert.True(ImageFileFormats.TryFromExtension(extension, out var format));
        Assert.Equal(expected, format);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("png")]
    [InlineData(".tiff")]
    [InlineData(".pdf")]
    public void TryFromExtension_UnsupportedExtension_ReturnsFalse(string? extension)
    {
        Assert.False(ImageFileFormats.TryFromExtension(extension, out _));
    }

    [Theory]
    [InlineData("#FF0000", true)]
    [InlineData("#00ff00", true)]
    [InlineData("#FF000080", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("FF0000", false)]
    [InlineData("#12345", false)]
    [InlineData("#1234567", false)]
    [InlineData("#GG0000", false)]
    [InlineData(" #FF0000", false)]
    public void IsValidHexColor_ChecksFormat(string? hexColor, bool expected)
    {
        Assert.Equal(expected, ImageProcessor.IsValidHexColor(hexColor));
    }

    [Theory]
    [InlineData("#FF0000", "FF0000FF")]
    [InlineData("#00ff00", "00FF00FF")]
    [InlineData("#000000", "000000FF")]
    [InlineData("#FF000080", "FF000080")]
    public void ParseColor_ReadsRgbAndAlpha(string hexColor, string expectedRgba)
    {
        var pixel = ImageProcessor.ParseColor(hexColor).ToPixel<Rgba32>();

        Assert.Equal(expectedRgba, $"{pixel.R:X2}{pixel.G:X2}{pixel.B:X2}{pixel.A:X2}");
    }

    [Fact]
    public async Task ApplyWatermarkAsync_DrawsTextInTopLeftCorner()
    {
        using var input = CreatePng(400, 300);
        using var output = new MemoryStream();

        await ImageProcessor.ApplyWatermarkAsync(input, output, Options(ImageFileFormat.Png));

        output.Position = 0;
        using var result = await Image.LoadAsync<Rgba32>(output);
        Assert.Equal(PngFormat.Instance, result.Metadata.DecodedImageFormat);
        Assert.Equal(new Size(400, 300), result.Size);
        Assert.True(HasRedPixel(result, new Rectangle(0, 0, 200, 60)), "No watermark pixels in the top-left corner.");
        Assert.False(HasRedPixel(result, new Rectangle(0, 200, 400, 100)), "Watermark pixels outside the corner.");
    }

    [Fact]
    public async Task ApplyWatermarkAsync_RotatedByExif_OrientsBeforeDrawing()
    {
        using var input = CreatePng(400, 200, ExifOrientationMode.RightTop);
        using var output = new MemoryStream();

        await ImageProcessor.ApplyWatermarkAsync(input, output, Options(ImageFileFormat.Png));

        output.Position = 0;
        using var result = await Image.LoadAsync<Rgba32>(output);
        Assert.Equal(new Size(200, 400), result.Size);
        Assert.True(HasRedPixel(result, new Rectangle(0, 0, 200, 60)), "No watermark pixels in the top-left corner.");
    }

    [Fact]
    public async Task ApplyWatermarkAsync_EncodesInRequestedFormat()
    {
        using var input = CreatePng(100, 100);
        using var output = new MemoryStream();

        await ImageProcessor.ApplyWatermarkAsync(input, output, Options(ImageFileFormat.Jpeg));

        output.Position = 0;
        Assert.Equal(JpegFormat.Instance, await Image.DetectFormatAsync(output));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ApplyWatermarkAsync_EmptyText_Throws(string text)
    {
        using var input = CreatePng(10, 10);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => ImageProcessor.ApplyWatermarkAsync(input,
            new MemoryStream(), Options(ImageFileFormat.Png) with { Text = text }));
    }

    [Fact]
    public async Task ApplyWatermarkAsync_InvalidColor_Throws()
    {
        using var input = CreatePng(10, 10);

        await Assert.ThrowsAsync<ArgumentException>(() => ImageProcessor.ApplyWatermarkAsync(input,
            new MemoryStream(), Options(ImageFileFormat.Png) with { HexColor = "red" }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(Double.NaN)]
    public async Task ApplyWatermarkAsync_InvalidFontSizeCoefficient_Throws(double coefficient)
    {
        using var input = CreatePng(10, 10);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ImageProcessor.ApplyWatermarkAsync(input,
            new MemoryStream(), Options(ImageFileFormat.Png) with { FontSizeCoefficient = coefficient }));
    }

    [Fact]
    public async Task AutoOrientAsync_RotatesByExifAndResetsOrientation()
    {
        using var input = CreatePng(400, 200, ExifOrientationMode.RightTop);
        using var output = new MemoryStream();

        await ImageProcessor.AutoOrientAsync(input, output, ImageFileFormat.Png);

        output.Position = 0;
        using var result = await Image.LoadAsync(output);
        Assert.Equal(new Size(200, 400), result.Size);
        var orientation = result.Metadata.ExifProfile?.TryGetValue(ExifTag.Orientation, out var value) == true
            ? value.Value
            : ExifOrientationMode.TopLeft;
        Assert.Equal(ExifOrientationMode.TopLeft, orientation);
    }

    [Theory]
    [InlineData(400, 200, 100, 80, 100, 50)]
    [InlineData(200, 400, 100, 80, 40, 80)]
    [InlineData(300, 300, 100, 80, 80, 80)]
    [InlineData(20, 10, 100, 80, 100, 50)]
    public async Task CreateJpegPreviewAsync_ResizesProportionallyToJpeg(int sourceWidth, int sourceHeight,
        int width, int height, int expectedWidth, int expectedHeight)
    {
        using var input = CreatePng(sourceWidth, sourceHeight);
        using var output = new MemoryStream();

        await ImageProcessor.CreateJpegPreviewAsync(input, output, width, height);

        output.Position = 0;
        using var result = await Image.LoadAsync(output);
        Assert.Equal(JpegFormat.Instance, result.Metadata.DecodedImageFormat);
        Assert.Equal(new Size(expectedWidth, expectedHeight), result.Size);
    }

    [Fact]
    public async Task Operations_NotAnImage_ThrowInvalidImageException()
    {
        var notAnImage = "not an image"u8.ToArray();

        await Assert.ThrowsAsync<InvalidImageException>(() =>
            ImageProcessor.CreateJpegPreviewAsync(new MemoryStream(notAnImage), new MemoryStream(), 10, 10));
        await Assert.ThrowsAsync<InvalidImageException>(() =>
            ImageProcessor.ApplyWatermarkAsync(new MemoryStream(notAnImage), new MemoryStream(),
                Options(ImageFileFormat.Png)));
        await Assert.ThrowsAsync<InvalidImageException>(() =>
            ImageProcessor.AutoOrientAsync(new MemoryStream(notAnImage), new MemoryStream(), ImageFileFormat.Png));
    }

    private static WatermarkOptions Options(ImageFileFormat outputFormat) => new()
    {
        Text = "Approved\nJohn Smith",
        HexColor = "#FF0000",
        FontSizeCoefficient = 0.05,
        OutputFormat = outputFormat
    };

    private static MemoryStream CreatePng(int width, int height, ushort? orientation = null)
    {
        using var image = new Image<Rgba32>(width, height, White);
        if (orientation.HasValue)
        {
            var exifProfile = new ExifProfile();
            exifProfile.SetValue(ExifTag.Orientation, orientation.Value);
            image.Metadata.ExifProfile = exifProfile;
        }

        var stream = new MemoryStream();
        image.SaveAsPng(stream);
        stream.Position = 0;

        return stream;
    }

    private static bool HasRedPixel(Image<Rgba32> image, Rectangle area)
    {
        var found = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = area.Top; y < area.Bottom && !found; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = area.Left; x < area.Right; x++)
                {
                    if (row[x] is { R: > 200, G: < 80, B: < 80 })
                    {
                        found = true;
                        break;
                    }
                }
            }
        });

        return found;
    }
}

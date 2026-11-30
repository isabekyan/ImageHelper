using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

namespace Isabekyan.ImageHelper;

/// <summary>
/// Image operations. Each operation reads the whole image from the input stream at its current position and writes
/// the result to the output stream; the caller owns and disposes both streams.
/// </summary>
public static partial class ImageProcessor
{
    private const string FontResourceName = "Isabekyan.ImageHelper.Resources.LiberationSans-Regular.ttf";

    // Watermark margin from the top-left corner: a share of the image side, but not less than MinMargin pixels.
    private const float MarginRatio = 0.01f;
    private const float MinMargin = 10f;

    private static readonly Lazy<FontFamily> WatermarkFontFamily = new(LoadWatermarkFontFamily);

    /// <summary>
    /// Rotates and flips the image according to its EXIF orientation and resets the orientation tag.
    /// </summary>
    /// <exception cref="InvalidImageException">The input is not a supported image.</exception>
    public static async Task AutoOrientAsync(Stream input, Stream output, ImageFileFormat outputFormat,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        var encoder = GetEncoder(outputFormat);

        using var image = await LoadAsync(input, cancellationToken);
        image.Mutate(ctx => ctx.AutoOrient());

        await image.SaveAsync(output, encoder, cancellationToken);
    }

    /// <summary>
    /// Orients the image as <see cref="AutoOrientAsync"/> does and draws the watermark text in its top-left corner.
    /// </summary>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    /// <exception cref="InvalidImageException">The input is not a supported image.</exception>
    public static async Task ApplyWatermarkAsync(Stream input, Stream output, WatermarkOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Text, $"{nameof(options)}.{nameof(options.Text)}");

        if (!IsValidHexColor(options.HexColor))
        {
            throw new ArgumentException($"Color '{options.HexColor}' is not in #RRGGBB or #RRGGBBAA format.",
                $"{nameof(options)}.{nameof(options.HexColor)}");
        }

        if (!Double.IsFinite(options.FontSizeCoefficient) || options.FontSizeCoefficient <= 0)
        {
            throw new ArgumentOutOfRangeException($"{nameof(options)}.{nameof(options.FontSizeCoefficient)}",
                options.FontSizeCoefficient, "Font size coefficient must be a positive number.");
        }

        var encoder = GetEncoder(options.OutputFormat);
        var color = ParseColor(options.HexColor);
        var fontFamily = WatermarkFontFamily.Value;

        using var image = await LoadAsync(input, cancellationToken);

        image.Mutate(ctx =>
        {
            // Orient first: font size and margins are calculated from the sides of the image as it is displayed.
            ctx.AutoOrient();

            var size = ctx.GetCurrentSize();
            var fontSize = Math.Sqrt((double)size.Width * size.Height) * options.FontSizeCoefficient;
            var font = fontFamily.CreateFont((float)fontSize);
            var origin = new PointF(
                Math.Max(size.Width * MarginRatio, MinMargin),
                Math.Max(size.Height * MarginRatio, MinMargin));

            ctx.DrawText(options.Text, font, color, origin);
        });

        await image.SaveAsync(output, encoder, cancellationToken);
    }

    /// <summary>
    /// Resizes the image proportionally and encodes it as JPEG: a landscape image gets the given
    /// <paramref name="width"/>, a portrait or square one the given <paramref name="height"/>.
    /// Smaller images are enlarged.
    /// </summary>
    /// <exception cref="InvalidImageException">The input is not a supported image.</exception>
    public static async Task CreateJpegPreviewAsync(Stream input, Stream output, int width, int height,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        using var image = await LoadAsync(input, cancellationToken);

        // Zero keeps the aspect ratio for that side.
        var isLandscape = image.Width > image.Height;
        image.Mutate(ctx => ctx.Resize(isLandscape ? width : 0, isLandscape ? 0 : height));

        await image.SaveAsync(output, new JpegEncoder(), cancellationToken);
    }

    /// <summary>
    /// Checks that the color is <c>#RRGGBB</c> or <c>#RRGGBBAA</c> (hex digits in any case, no surrounding spaces).
    /// </summary>
    public static bool IsValidHexColor([NotNullWhen(true)] string? hexColor) =>
        hexColor != null && HexColorRegex().IsMatch(hexColor);

    internal static Color ParseColor(string hexColor) => Color.ParseHex(hexColor);

    private static async Task<Image> LoadAsync(Stream input, CancellationToken cancellationToken)
    {
        try
        {
            return await Image.LoadAsync(input, cancellationToken);
        }
        catch (ImageFormatException e)
        {
            throw new InvalidImageException($"The input is not a supported image: {e.Message}", e);
        }
    }

    private static IImageEncoder GetEncoder(ImageFileFormat format) => format switch
    {
        ImageFileFormat.Jpeg => new JpegEncoder(),
        ImageFileFormat.Png => new PngEncoder(),
        ImageFileFormat.Bmp => new BmpEncoder(),
        ImageFileFormat.Gif => new GifEncoder(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported image format.")
    };

    private static FontFamily LoadWatermarkFontFamily()
    {
        using var stream = typeof(ImageProcessor).Assembly.GetManifestResourceStream(FontResourceName)
                           ?? throw new InvalidOperationException(
                               $"Embedded resource '{FontResourceName}' was not found.");

        return new FontCollection().Add(stream);
    }

    [GeneratedRegex("^#(?:[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}

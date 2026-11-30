# ImageHelper

`Isabekyan.ImageHelper` is a small .NET library of image operations built on
[ImageSharp](https://github.com/SixLabors/ImageSharp). It does three things:

- **Auto-orientation:** rotates and flips an image according to its EXIF orientation tag, then resets the tag.
- **Text watermark:** draws text in the top-left corner of an image, sized relative to the image.
- **JPEG preview:** resizes an image proportionally and encodes it as JPEG.

Target framework: .NET 10.

## Usage

All operations are static async methods on `ImageProcessor`. Each one reads the whole image from the input stream,
starting at the stream's current position, and writes the result to the output stream. The caller owns both streams
and disposes them. Every method accepts an optional `CancellationToken`.

### Auto-orient

```csharp
using Isabekyan.ImageHelper;

await using var input = File.OpenRead("photo.jpg");
await using var output = File.Create("photo-oriented.jpg");

await ImageProcessor.AutoOrientAsync(input, output, ImageFileFormat.Jpeg);
```

### Watermark

```csharp
var options = new WatermarkOptions
{
    Text = "Approved\nJohn Smith",
    HexColor = "#FF000080",        // #RRGGBB or #RRGGBBAA
    FontSizeCoefficient = 0.05,
    OutputFormat = ImageFileFormat.Png
};

await ImageProcessor.ApplyWatermarkAsync(input, output, options);
```

How the watermark is drawn:

- The image is auto-oriented first, so the text lands in the top-left corner of the image as it is displayed.
- Font size is `sqrt(width * height) * FontSizeCoefficient`, so it scales with the image area rather than one side.
- The text is offset from the corner by 1% of each side, and by at least 10 px.
- Line breaks (`\n`) are kept. Long lines are not wrapped and can run past the right edge.
- The font is Liberation Sans Regular, which is embedded in the assembly and metric-compatible with Arial.

| Option                | Rule                                                              |
|-----------------------|-------------------------------------------------------------------|
| `Text`                | Required. Must not be empty or whitespace.                        |
| `HexColor`            | Required. `#RRGGBB` or `#RRGGBBAA`, hex digits in any case.       |
| `FontSizeCoefficient` | Required. Must be a positive finite number.                       |
| `OutputFormat`        | Required. The format the result is encoded in.                    |

### JPEG preview

```csharp
// A landscape image becomes 320 px wide; a portrait or square one becomes 240 px high.
await ImageProcessor.CreateJpegPreviewAsync(input, output, width: 320, height: 240);
```

The aspect ratio is always kept. Only one side is constrained: `width` for landscape images, `height` for portrait and
square ones. Images smaller than the target are enlarged.

### Helpers

```csharp
// Map a file extension (with the leading dot, case-insensitive) to an output format.
if (ImageFileFormats.TryFromExtension(Path.GetExtension(fileName), out var format))
{
    // format is Jpeg (.jpg/.jpeg), Png, Bmp or Gif
}

// Check a watermark color before building WatermarkOptions.
bool ok = ImageProcessor.IsValidHexColor("#00ff00"); // true
```

## Formats

- **Output:** JPEG, PNG, BMP and GIF (`ImageFileFormat`). `CreateJpegPreviewAsync` always writes JPEG.
- **Input:** any format ImageSharp decodes by default: the four above and others such as TIFF, WebP and TGA.

## Errors

| Exception                     | When                                                                        |
|-------------------------------|-----------------------------------------------------------------------------|
| `ArgumentNullException`       | A stream or `options` is `null`.                                            |
| `ArgumentException`           | The watermark text is empty or the color is not `#RRGGBB`/`#RRGGBBAA`.      |
| `ArgumentOutOfRangeException` | The font size coefficient, preview width or height, or output format is invalid. |
| `InvalidImageException`       | The input is not an image in a supported format, or it is corrupted.        |

Arguments are validated before the input stream is read.

## Building from source

ImageSharp 3.2 and later checks for a Six Labors license key at build time in every project that references it
directly. The library project reads the key from the `SIXLABORS_LICENSE_KEY` environment variable, which must hold
the full license string:

```powershell
[Environment]::SetEnvironmentVariable("SIXLABORS_LICENSE_KEY", "<license string>", "User")
```

Then build and test:

```powershell
dotnet build ImageHelper.slnx
```

```powershell
dotnet test ImageHelper.slnx
```

### Project layout

```
src/
  Isabekyan.ImageHelper/         The library
    Resources/                   Embedded watermark font and its license
  Isabekyan.ImageHelper.Tests/   xUnit tests
```

## Licenses

- This library: MIT, see [LICENSE](LICENSE).
- ImageSharp and ImageSharp.Drawing: [Six Labors Split License](https://github.com/SixLabors/ImageSharp/blob/main/LICENSE).
  Check that your use is covered.
- Liberation Sans 2.1.5: SIL Open Font License 1.1, see
  [LiberationSans-LICENSE.txt](src/Isabekyan.ImageHelper/Resources/LiberationSans-LICENSE.txt). The license text ships
  in the NuGet package next to the font.

using Microsoft.Maui.Controls.Shapes;
using SkiaSharp;

namespace PictureApp.Services;

public class PictureProcessorOptions
{
    public int ShortestSide { get; set; } = 600;

    public int CompressionQuality { get; set; } = 90;

    public string Directory { get; set; } = "Pictures";
}

public interface IPictureProcessor
{
    Task<string?> ProcessAsync(FileResult picture, PictureProcessorOptions options);
}

public class PictureProcessor : IPictureProcessor
{
    // Formats without scaled decoding (PNG, GIF, BMP) are decoded at full size, 4 bytes per pixel.
    // 50 MP = 200 MB. Tune this to your lowest-end supported device.
    private const long MaxDecodePixels = 50_000_000;

    // Prevent simultaneous high-resolution image decoding.
    private static readonly SemaphoreSlim ProcessingGate = new(1, 1);

    public async Task<string?> ProcessAsync(FileResult picture, PictureProcessorOptions options)
    {
        if (picture == null)
            return null;

        options ??= new PictureProcessorOptions();

        if (options.ShortestSide <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "ShortestSide must be positive.");

        await ProcessingGate.WaitAsync().ConfigureAwait(false);

        try
        {
            using var input = await picture.OpenReadAsync().ConfigureAwait(false);

            // SkiaSharp operations are synchronous.
            // Keep decoding, transforming and encoding off the UI thread.
            return await Task.Run(() => ProcessCore(input, options)).ConfigureAwait(false);
        }
        finally
        {
            ProcessingGate.Release();
        }
    }

    private static string ProcessCore(Stream input, PictureProcessorOptions options)
    {
        using var bitmap = LoadOrientedAndResized(input, options.ShortestSide);

        int quality = Math.Clamp(options.CompressionQuality, 0, 100);

        return SaveJpeg(bitmap, options.Directory, quality);
    }

    // The codec and the decoded source are released when this returns,
    // so only the small output bitmap is alive while encoding.
    private static SKBitmap LoadOrientedAndResized(Stream input, int shortestSide)
    {
        using var codec = SKCodec.Create(input, out var createResult)
            ?? throw new InvalidDataException($"Unable to open image: {createResult}");

        var orientation = codec.EncodedOrigin;
        bool isOpaque = codec.Info.AlphaType == SKAlphaType.Opaque;

        SKBitmap? decoded = Decode(codec, GetDecodeSize(codec, shortestSide));

        try
        {
            bool swapped = SwapsDimensions(orientation);
            int orientedWidth = swapped ? decoded.Height : decoded.Width;
            int orientedHeight = swapped ? decoded.Width : decoded.Height;

            // Shortest side = shortestSide, without upscaling.
            float scale = Math.Min(1f, (float)shortestSide / Math.Min(orientedWidth, orientedHeight));
            int outputWidth = Math.Max(1, (int)Math.Round(orientedWidth * scale));
            int outputHeight = Math.Max(1, (int)Math.Round(orientedHeight * scale));

            bool canUseDecodedBitmap =
                isOpaque && // JPEG has no alpha: transparent images must be drawn onto white
                orientation == SKEncodedOrigin.TopLeft &&
                outputWidth == orientedWidth &&
                outputHeight == orientedHeight;

            if (canUseDecodedBitmap)
            {
                var result = decoded;
                decoded = null; // ownership moves to the caller
                return result;
            }

            return Draw(decoded, orientation, outputWidth, outputHeight, scale);
        }
        finally
        {
            decoded?.Dispose();
        }
    }

    // GetScaledDimensions rounds to the NEAREST supported scale, which can be smaller than
    // requested. Take the smallest one that still covers the target.
    private static SKSizeI GetDecodeSize(SKCodec codec, int shortestSide)
    {
        var full = new SKSizeI(codec.Info.Width, codec.Info.Height);
        int required = Math.Min(shortestSide, Math.Min(full.Width, full.Height));

        // JPEG supports n/8. WebP supports any scale. PNG always returns the full size.
        for (int eighths = 1; eighths < 8; eighths++)
        {
            var size = codec.GetScaledDimensions(eighths / 8f);

            if (Math.Min(size.Width, size.Height) >= required)
                return size;
        }

        return full;
    }

    private static SKBitmap Decode(SKCodec codec, SKSizeI size)
    {
        if ((long)size.Width * size.Height > MaxDecodePixels)
            throw new InvalidDataException($"Image is too large to decode: {size.Width}x{size.Height}");

        // An explicit color space makes Skia convert wide-gamut (Display P3) photos to sRGB.
        using var srgb = SKColorSpace.CreateSrgb();

        var bitmap = new SKBitmap(
            new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));

        try
        {
            var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());

            if (result != SKCodecResult.Success)
                throw new InvalidDataException($"Unable to decode image: {result}");

            // Lets SKImage.FromBitmap share the pixels instead of copying them.
            bitmap.SetImmutable();
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static SKBitmap Draw(
        SKBitmap source,
        SKEncodedOrigin orientation,
        int outputWidth,
        int outputHeight,
        float scale)
    {
        var matrix = CreateMatrix(source, orientation, outputWidth, outputHeight);

        // Cubic resampling aliases when shrinking by more than half, so use mipmaps there.
        var sampling = scale < 0.5f
            ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
            : new SKSamplingOptions(SKCubicResampler.Mitchell);

        var output = new SKBitmap(
            new SKImageInfo(outputWidth, outputHeight, SKColorType.Rgba8888, SKAlphaType.Premul, source.ColorSpace));

        try
        {
            using var canvas = new SKCanvas(output);
            using var image = SKImage.FromBitmap(source);

            canvas.Clear(SKColors.White);
            canvas.SetMatrix(in matrix);
            canvas.DrawImage(image, 0, 0, sampling);
            canvas.Flush();

            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private static string SaveJpeg(SKBitmap bitmap, string directory, int quality)
    {
        string destinationDirectory = System.IO.Path.Combine(FileSystem.AppDataDirectory, directory);
        Directory.CreateDirectory(destinationDirectory);

        // Unique name: gallery file names repeat, and overwriting could lose a photo
        // that has not been uploaded yet.
        string destinationPath = System.IO.Path.Combine(destinationDirectory, $"{Guid.NewGuid():N}.jpg");
        string temporaryPath = destinationPath + ".tmp";

        try
        {
            using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                // Encodes straight from the bitmap's pixels into the file.
                if (!bitmap.Encode(output, SKEncodedImageFormat.Jpeg, quality))
                    throw new InvalidDataException("JPEG encoding failed.");

                output.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, destinationPath);
        }
        catch
        {
            File.Delete(temporaryPath); // no-op if it does not exist
            throw;
        }

        return destinationPath;
    }

    private static bool SwapsDimensions(SKEncodedOrigin orientation) =>
        orientation is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;

    private static SKMatrix CreateMatrix(SKBitmap source, SKEncodedOrigin orientation, int width, int height)
    {
        bool swapped = SwapsDimensions(orientation);

        float sx = (float)(swapped ? height : width) / source.Width;
        float sy = (float)(swapped ? width : height) / source.Height;

        // SKMatrix(scaleX, skewX, transX, skewY, scaleY, transY, persp0, persp1, persp2)
        return orientation switch
        {
            SKEncodedOrigin.TopLeft => new SKMatrix(sx, 0, 0, 0, sy, 0, 0, 0, 1),                    // 1
            SKEncodedOrigin.TopRight => new SKMatrix(-sx, 0, width, 0, sy, 0, 0, 0, 1),              // 2
            SKEncodedOrigin.BottomRight => new SKMatrix(-sx, 0, width, 0, -sy, height, 0, 0, 1),     // 3
            SKEncodedOrigin.BottomLeft => new SKMatrix(sx, 0, 0, 0, -sy, height, 0, 0, 1),           // 4
            SKEncodedOrigin.LeftTop => new SKMatrix(0, sy, 0, sx, 0, 0, 0, 0, 1),                    // 5
            SKEncodedOrigin.RightTop => new SKMatrix(0, -sy, width, sx, 0, 0, 0, 0, 1),              // 6
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -sy, width, -sx, 0, height, 0, 0, 1),     // 7
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, sy, 0, -sx, 0, height, 0, 0, 1),           // 8
            _ => throw new NotSupportedException($"Unsupported EXIF orientation: {orientation}"),
        };
    }
}
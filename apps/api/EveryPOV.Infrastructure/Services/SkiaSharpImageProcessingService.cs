using EveryPOV.Application.Abstractions;
using SkiaSharp;

namespace EveryPOV.Infrastructure.Services;

public sealed class SkiaSharpImageProcessingService : IImageProcessingService
{
    private const int MaxImageDimension = 16000;
    private const long MaxPixelCount = 100_000_000; // 100 MP guard against decompression bombs

    public async Task<ImageValidationAndThumbnailResult> ValidateAndCreateThumbnailAsync(
        Stream originalStream,
        int maxThumbnailWidth,
        int quality,
        CancellationToken ct = default)
    {
        using var buffer = new MemoryStream();
        await originalStream.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        var detectedMime = DetectImageMimeType(bytes);
        if (detectedMime is null)
        {
            return new ImageValidationAndThumbnailResult(false, "File content does not match a supported image format (JPEG, PNG, or WebP).", null, 0, 0, null);
        }

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return new ImageValidationAndThumbnailResult(false, "Image could not be decoded.", detectedMime, 0, 0, null);
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || info.Width > MaxImageDimension || info.Height > MaxImageDimension || (long)info.Width * info.Height > MaxPixelCount)
        {
            return new ImageValidationAndThumbnailResult(false, "Image dimensions are outside supported limits.", detectedMime, info.Width, info.Height, null);
        }

        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
        {
            return new ImageValidationAndThumbnailResult(false, "Image bitmap decoding failed.", detectedMime, info.Width, info.Height, null);
        }

        // Apply EXIF orientation and render onto a clean bitmap without EXIF/GPS metadata.
        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        var targetWidth = Math.Min(oriented.Width, Math.Max(64, maxThumbnailWidth));
        var targetHeight = (int)Math.Max(1, Math.Round((double)oriented.Height * targetWidth / oriented.Width));

        var resizeInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var resized = oriented.Resize(resizeInfo, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        if (resized is null)
        {
            return new ImageValidationAndThumbnailResult(false, "Thumbnail resizing failed.", detectedMime, oriented.Width, oriented.Height, null);
        }

        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, Math.Clamp(quality, 40, 95));
        if (encoded is null)
        {
            return new ImageValidationAndThumbnailResult(false, "WebP thumbnail encoding failed.", detectedMime, oriented.Width, oriented.Height, null);
        }

        return new ImageValidationAndThumbnailResult(
            IsValid: true,
            FailureReason: null,
            DetectedMimeType: detectedMime,
            Width: oriented.Width,
            Height: oriented.Height,
            ThumbnailWebpBytes: encoded.ToArray());
    }

    private static string? DetectImageMimeType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return "image/png";
        }

        if (bytes.Length >= 12 &&
            bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
            bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
        {
            return "image/webp";
        }

        return null;
    }

    private static SKBitmap ApplyOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft || origin == SKEncodedOrigin.Default)
        {
            return bitmap.Copy();
        }

        var rotated = origin is SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom
            ? new SKBitmap(bitmap.Height, bitmap.Width)
            : new SKBitmap(bitmap.Width, bitmap.Height);

        using var canvas = new SKCanvas(rotated);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, bitmap.Width / 2f, 0);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, bitmap.Width / 2f, bitmap.Height / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, 0, bitmap.Height / 2f);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(0, bitmap.Width);
                canvas.RotateDegrees(-90);
                canvas.Scale(-1, 1, bitmap.Width / 2f, 0);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(bitmap.Height, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(bitmap.Height, bitmap.Width);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1, bitmap.Width / 2f, 0);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, bitmap.Width);
                canvas.RotateDegrees(-90);
                break;
        }

        canvas.DrawBitmap(bitmap, 0, 0);
        return rotated;
    }
}

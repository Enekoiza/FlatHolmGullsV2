namespace Infrastructure.Storage;

using SkiaSharp;

/// <summary>
/// Turns the bytes of a stored photo into a small, upright, opaque JPEG. Pure in-memory work — the
/// caller owns every file, marker and concurrency concern.
/// </summary>
internal static class SkiaThumbnailRenderer
{
    internal const int MaxDimension = 500;
    internal const int JpegQuality = 78;

    // Comfortably above real phone camera output (including 48-108MP modes — an iPhone 16 Pro's
    // 48MP shot is already 2% under a 50M budget) while still rejecting a small file that claims
    // absurd dimensions (e.g. a 1MB PNG that decodes to 25000x25000) from the header alone.
    private const long MaxDecodablePixels = 100_000_000;

    // Bounds the pixel buffer of a single decode, after any reduced-scale decoding the format
    // supports. When downscaling, linear mipmap sampling adds up to about a third more on top.
    // Each decode also holds two copies of the source file (the read buffer and Skia's copy), and
    // a third on upload (the caller's array), each bounded by Upload:MaxFileSizeBytes. The limit
    // is per decode, not process-wide: concurrency is bounded by
    // FileSystemPhotoStorage.ThumbnailGenerationGate, so worst-case memory is roughly
    // ProcessorCount x (4/3 x this limit + a few source-sized buffers).
    private const long MaxDecodeBufferBytes = 256L * 1024 * 1024;

    public static ThumbnailRendering Render(ReadOnlySpan<byte> source)
    {
        // Only the header is parsed here; nothing is allocated for pixels until the checks pass.
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return ThumbnailRendering.Rejected("it is not a decodable image");
        }

        // Uploads are restricted to these three by their leading bytes; holding the decoder to the
        // same list keeps every other format Skia understands out of reach.
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
        {
            return ThumbnailRendering.Rejected($"{codec.EncodedFormat} is not a supported format");
        }

        var size = codec.Info.Size;
        if ((long)size.Width * size.Height > MaxDecodablePixels)
        {
            return ThumbnailRendering.Rejected($"{size.Width}x{size.Height} exceeds the decodable pixel budget");
        }

        var decodeSize = SmallestDecodeSize(codec);
        var decodeInfo = new SKImageInfo(
            decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        if (decodeInfo.BytesSize64 > MaxDecodeBufferBytes)
        {
            return ThumbnailRendering.Rejected($"{size.Width}x{size.Height} exceeds the decode buffer limit");
        }

        using var decoded = new SKBitmap();
        if (!decoded.TryAllocPixels(decodeInfo))
        {
            return ThumbnailRendering.Unavailable("the pixel buffer could not be allocated");
        }

        // A truncated or partly damaged file still yields the rows that could be read, which is
        // more useful in a grid than no thumbnail at all.
        var result = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput or SKCodecResult.ErrorInInput))
        {
            return ThumbnailRendering.Rejected($"decoding failed with {result}");
        }

        var jpeg = Encode(decoded, size, codec.EncodedOrigin);
        return jpeg is null
            ? ThumbnailRendering.Unavailable("the thumbnail could not be drawn or encoded")
            : ThumbnailRendering.Success(jpeg);
    }

    /// <summary>
    /// The smallest size the decoder can produce directly that is still at least as large as the
    /// thumbnail. JPEG and WebP support reduced-scale decoding; PNG always reports its full size.
    /// </summary>
    private static SKSizeI SmallestDecodeSize(SKCodec codec)
    {
        var full = codec.Info.Size;
        for (var eighths = 1; eighths < 8; eighths++)
        {
            var candidate = codec.GetScaledDimensions(eighths / 8f);
            if (Math.Max(candidate.Width, candidate.Height) >= MaxDimension)
            {
                return candidate;
            }
        }

        return full;
    }

    private static byte[]? Encode(SKBitmap decoded, SKSizeI sourceSize, SKEncodedOrigin origin)
    {
        // Origins from LeftTop onwards are rotated a quarter turn, so width and height swap.
        var swapsAxes = origin >= SKEncodedOrigin.LeftTop;
        var uprightWidth = swapsAxes ? sourceSize.Height : sourceSize.Width;
        var uprightHeight = swapsAxes ? sourceSize.Width : sourceSize.Height;

        var scale = (double)MaxDimension / Math.Max(uprightWidth, uprightHeight);
        var width = Math.Max(1, (int)Math.Round(uprightWidth * scale));
        var height = Math.Max(1, (int)Math.Round(uprightHeight * scale));

        using var thumbnail = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(thumbnail))
        {
            // JPEG has no alpha channel — flatten any transparency onto white.
            canvas.Clear(SKColors.White);

            // Phone photos routinely carry an EXIF orientation tag that decoding does not apply.
            var orientation = OrientationMatrix(origin, width, height);
            canvas.Concat(in orientation);
            canvas.Scale(
                (float)(swapsAxes ? height : width) / decoded.Width,
                (float)(swapsAxes ? width : height) / decoded.Height);

            var sampling = scale < 1
                ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
                : new SKSamplingOptions(SKCubicResampler.Mitchell);
            using var pixels = decoded.PeekPixels();
            using var image = pixels is null ? null : SKImage.FromPixels(pixels);
            if (image is null)
            {
                return null;
            }

            canvas.DrawImage(image, 0, 0, sampling);
        }

        // Re-encoding from raw pixels carries no metadata over: the original already exposes any
        // embedded GPS/EXIF data via the public /photos/{name} route, but there's no reason for
        // the thumbnail to carry a second, redundant copy of it.
        using var encoded = thumbnail.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        return encoded?.ToArray();
    }

    /// <summary>Maps stored pixel coordinates onto an upright canvas of the given size.</summary>
    private static SKMatrix OrientationMatrix(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}

/// <summary>
/// The outcome of a rendering attempt. A permanent failure is a property of the file, so retrying
/// is pointless; any other failure is worth another attempt later.
/// </summary>
internal sealed record ThumbnailRendering(byte[]? Jpeg, string? Failure, bool IsPermanent)
{
    public static ThumbnailRendering Success(byte[] jpeg) => new(jpeg, null, false);

    public static ThumbnailRendering Rejected(string failure) => new(null, failure, true);

    public static ThumbnailRendering Unavailable(string failure) => new(null, failure, false);
}

#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using HarmonyOS.Bindings.NativeNode;

namespace Microsoft.Maui.Graphics.Platform;

/// <summary>
/// A MAUI image backed by a real ImageKit/OH_Drawing PixelMap.
/// Constructing from a native PixelMap transfers ownership to this object.
/// </summary>
public sealed class PlatformImage : IImage
{
    private OHDrawingPixelMap? _pixelMap;
    private readonly byte[]? _encodedImage;
    private readonly ImageFormat? _encodedFormat;

    public PlatformImage(OHDrawingPixelMap pixelMap)
        : this(pixelMap, null, null)
    {
    }

    private PlatformImage(OHDrawingPixelMap pixelMap, byte[]? encodedImage, ImageFormat? encodedFormat)
    {
        _pixelMap = pixelMap ?? throw new ArgumentNullException(nameof(pixelMap));
        _encodedImage = encodedImage;
        _encodedFormat = encodedFormat;
    }

    internal OHDrawingPixelMap NativePixelMap => _pixelMap ?? throw new ObjectDisposedException(nameof(PlatformImage));

    public float Width => NativePixelMap.Width;
    public float Height => NativePixelMap.Height;

    /// <summary>Decodes compressed image bytes synchronously through OH_ImageSourceNative (API 12).</summary>
    public static PlatformImage FromStream(Stream stream, ImageFormat formatHint = ImageFormat.Png)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("The image stream must be readable.", nameof(stream));
        _ = formatHint; // ImageKit sniffs the data; the hint is never used to mislabel bytes.

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var pixelMap = OHDrawingPixelMap.Decode(bytes);
        try
        {
            return new PlatformImage(pixelMap, bytes, DetectFormat(bytes));
        }
        catch
        {
            pixelMap.Dispose();
            throw;
        }
    }

    public IImage Downsize(float maxWidthOrHeight, bool disposeOriginal = false)
        => throw ResizeNotSupported();

    public IImage Downsize(float maxWidth, float maxHeight, bool disposeOriginal = false)
        => throw ResizeNotSupported();

    public IImage Resize(float width, float height, ResizeMode resizeMode = ResizeMode.Fit, bool disposeOriginal = false)
        => throw ResizeNotSupported();

    private static NotSupportedException ResizeNotSupported()
        => new("HarmonyOS PlatformImage currently supports decoding and drawing, not native resize/downsize operations.");

    /// <summary>
    /// Writes the original encoded bytes only when the requested format matches the detected PNG/JPEG format.
    /// PixelMap-only images and transcoding are rejected explicitly.
    /// </summary>
    public void Save(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite) throw new ArgumentException("The destination stream must be writable.", nameof(stream));
        if (!float.IsFinite(quality) || quality < 0 || quality > 1)
            throw new ArgumentOutOfRangeException(nameof(quality));
        _ = NativePixelMap;

        if (_encodedImage is null || _encodedFormat is null)
            throw new NotSupportedException("The original encoded format is unknown or this image only contains a native PixelMap.");
        if (_encodedFormat.Value != format || (_encodedFormat.Value == ImageFormat.Jpeg && quality != 1f))
            throw new NotSupportedException("HarmonyOS PlatformImage does not currently transcode or recompress images.");

        stream.Write(_encodedImage, 0, _encodedImage.Length);
    }

    public async Task SaveAsync(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite) throw new ArgumentException("The destination stream must be writable.", nameof(stream));
        if (!float.IsFinite(quality) || quality < 0 || quality > 1)
            throw new ArgumentOutOfRangeException(nameof(quality));
        _ = NativePixelMap;

        if (_encodedImage is null || _encodedFormat is null)
            throw new NotSupportedException("The original encoded format is unknown or this image only contains a native PixelMap.");
        if (_encodedFormat.Value != format || (_encodedFormat.Value == ImageFormat.Jpeg && quality != 1f))
            throw new NotSupportedException("HarmonyOS PlatformImage does not currently transcode or recompress images.");

        await stream.WriteAsync(_encodedImage, 0, _encodedImage.Length).ConfigureAwait(false);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.DrawImage(this, dirtyRect.X, dirtyRect.Y, dirtyRect.Width, dirtyRect.Height);
    }

    public IImage ToPlatformImage() => this;

    public void Dispose()
    {
        _pixelMap?.Dispose();
        _pixelMap = null;
    }

    private static ImageFormat? DetectFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4e && bytes[3] == 0x47 &&
            bytes[4] == 0x0d && bytes[5] == 0x0a && bytes[6] == 0x1a && bytes[7] == 0x0a)
            return ImageFormat.Png;
        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
            return ImageFormat.Jpeg;
        return null;
    }
}

public sealed class PlatformImageLoadingService : IImageLoadingService
{
    public IImage FromStream(Stream stream, ImageFormat formatHint = ImageFormat.Png)
        => PlatformImage.FromStream(stream, formatHint);
}

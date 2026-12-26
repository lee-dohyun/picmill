using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Imaging;

public enum ImageFormat
{
    Png,
    Jpeg,
    Webp,
}

/// <param name="Quality">JPG와 WebP의 품질(1~100). PNG는 화질을 줄이지 않으므로 쓰지 않는다.</param>
/// <param name="Background">JPG처럼 투명한 부분을 담지 못하는 형식에서 투명한 자리에 채울 색.</param>
public sealed record EncodeOptions(ImageFormat Format, int Quality = 90, SKColor? Background = null);

public sealed class ImageEncoder(EncodeOptions options) : IImageEncoder
{
    public string Extension => options.Format switch
    {
        ImageFormat.Png => ".png",
        ImageFormat.Jpeg => ".jpg",
        _ => ".webp",
    };

    public void Encode(SKBitmap image, Stream output)
    {
        var (name, limit) = options.Format switch
        {
            ImageFormat.Jpeg => ("JPG", 65_535),
            ImageFormat.Webp => ("WebP", 16_383),
            _ => ("PNG", int.MaxValue),
        };
        if (Math.Max(image.Width, image.Height) > limit)
        {
            throw new JobException($"{name}는 가로나 세로가 {limit:N0}픽셀을 넘을 수 없습니다. 다른 형식을 고르세요.");
        }

        var flatten = options.Format == ImageFormat.Jpeg && image.AlphaType != SKAlphaType.Opaque;
        using var flat = flatten ? Bitmaps.Flatten(image, options.Background ?? SKColors.White) : null;
        using var pixels = (flat ?? image).PeekPixels() ?? throw new OutOfMemoryException();
        var quality = Math.Clamp(options.Quality, 1, 100);
        // 파일에 바로 쓰지 않는다. 디스크가 가득 차서 난 예외가 네이티브 코드를 지나가면 앱이 종료된다.
        using var data = options.Format switch
        {
            ImageFormat.Png => pixels.Encode(SKPngEncoderOptions.Default),
            // 높은 품질에서는 색 정보도 줄이지 않는다. 줄이면 색이 있는 글자의 가장자리가 번진다.
            ImageFormat.Jpeg => pixels.Encode(new SKJpegEncoderOptions(
                quality,
                quality >= 90 ? SKJpegEncoderDownsample.Downsample444 : SKJpegEncoderDownsample.Downsample420,
                SKJpegEncoderAlphaOption.Ignore)),
            _ => pixels.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, quality)),
        };
        if (data is null) throw new JobException($"{name}로 저장하지 못했습니다.");
        data.SaveTo(output);
    }
}

using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Imaging;

internal static class Bitmaps
{
    /// <summary>한 장의 최대 크기(2억 5천만 화소, 메모리 약 1GB). 넘으면 메모리가 모자라 앱이 멈출 수 있다.</summary>
    public const long MaxPixels = 250_000_000;

    /// <summary>모든 단계가 쓰는 색 공간. 원본에 다른 색 정보가 있으면 읽을 때 여기로 바꾼다.</summary>
    public static readonly SKColorSpace Srgb = SKColorSpace.CreateSrgb();

    public static SKImageInfo Info(int width, int height, bool opaque) =>
        new(width, height, SKImageInfo.PlatformColorType, opaque ? SKAlphaType.Opaque : SKAlphaType.Premul, Srgb);

    public static SKBitmap Allocate(SKImageInfo info)
    {
        var bitmap = new SKBitmap();
        if (bitmap.TryAllocPixels(info)) return bitmap;
        bitmap.Dispose();
        throw new OutOfMemoryException();
    }

    public static void RequireSize(long width, long height, string advice = "")
    {
        if (width * height > MaxPixels) throw new JobException($"이미지가 너무 큽니다({width:N0}×{height:N0}). {advice}".TrimEnd());
    }

    /// <summary>사진에 적힌 방향대로 바로 세운다. 받은 이미지는 정리하고 새 이미지를 돌려준다.</summary>
    public static SKBitmap Orient(SKBitmap image, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft || !Enum.IsDefined(origin)) return image;
        using (image)
        {
            float w = image.Width, h = image.Height;
            // 원본의 (x, y)가 옮겨 갈 자리
            var matrix = origin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
                _ => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            };
            var turned = origin >= SKEncodedOrigin.LeftTop;
            var info = image.Info.WithSize(turned ? image.Height : image.Width, turned ? image.Width : image.Height);
            return Draw(image, info, SKColors.Transparent, matrix);
        }
    }

    /// <summary>투명한 부분을 배경색으로 채운 새 이미지를 만든다.</summary>
    public static SKBitmap Flatten(SKBitmap image, SKColor background) =>
        Draw(image, image.Info.WithAlphaType(SKAlphaType.Opaque), background.WithAlpha(255), SKMatrix.Identity);

    private static SKBitmap Draw(SKBitmap image, SKImageInfo info, SKColor background, SKMatrix matrix)
    {
        var result = Allocate(info);
        using var canvas = new SKCanvas(result);
        canvas.Clear(background);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return result;
    }
}

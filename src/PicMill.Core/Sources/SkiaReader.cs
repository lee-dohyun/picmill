using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Sources;

/// <summary>PNG, JPG, WebP, BMP, GIF를 읽는다. 확장자와 실제 형식이 달라도 내용으로 판단한다.</summary>
public sealed class SkiaReader : ISourceReader
{
    internal static readonly HashSet<string> Extensions = new(
        [".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".webp", ".bmp", ".dib", ".gif"], StringComparer.OrdinalIgnoreCase);

    public bool CanRead(string path) => Extensions.Contains(Path.GetExtension(path));

    public IImageSource Open(string path, CancellationToken cancellation)
    {
        // 네이티브 코드가 읽는 동안 드라이브가 끊기면 앱이 종료될 수 있어 먼저 모두 읽는다
        using var data = SKData.CreateCopy(FileAccessor.ReadAll(path));
        var codec = SKCodec.Create(data) ?? throw new JobException("이미지를 읽을 수 없습니다. 파일이 손상되었거나 다른 형식입니다.");
        return new Source(codec);
    }

    private sealed class Source(SKCodec codec) : IImageSource
    {
        public IReadOnlyList<int> Pages { get; } = [1];
        public int PageCount => 1;
        public string? Note { get; } = codec.FrameCount > 1 ? "움직이는 이미지라 첫 장면만 저장했습니다." : null;

        public SKBitmap Load(int page)
        {
            Bitmaps.RequireSize(codec.Info.Width, codec.Info.Height);
            var info = Bitmaps.Info(codec.Info.Width, codec.Info.Height, codec.Info.AlphaType == SKAlphaType.Opaque);
            var bitmap = Bitmaps.Allocate(info);
            var result = codec.GetPixels(info, bitmap.GetPixels());
            if (result == SKCodecResult.Success) return Bitmaps.Orient(bitmap, codec.EncodedOrigin);
            bitmap.Dispose();
            throw new JobException(result is SKCodecResult.IncompleteInput or SKCodecResult.ErrorInInput
                ? "이미지가 끝까지 저장되지 않았거나 손상되었습니다."
                : $"이미지를 읽지 못했습니다. ({result})");
        }

        public void Dispose() => codec.Dispose();
    }
}

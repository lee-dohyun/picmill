using System.Runtime.InteropServices;
using BitMiracle.LibTiff.Classic;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Sources;

/// <summary>TIFF를 읽는다. 여러 쪽이 들어 있으면 모두 꺼낸다.</summary>
public sealed class TiffReader : ISourceReader
{
    static TiffReader() => Tiff.SetErrorHandler(new Quiet());

    public bool CanRead(string path) => Path.GetExtension(path).ToLowerInvariant() is ".tif" or ".tiff";

    public IImageSource Open(string path, CancellationToken cancellation)
    {
        var stream = FileAccessor.Open(path);
        try
        {
            var tiff = Tiff.ClientOpen(Path.GetFileName(path), "r", stream, new TiffStream())
                ?? throw new JobException("TIFF 파일을 읽을 수 없습니다. 파일이 손상되었거나 다른 형식입니다.");
            return new Source(stream, tiff);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private sealed class Source : IImageSource
    {
        private readonly Stream _stream;
        private readonly Tiff _tiff;

        public Source(Stream stream, Tiff tiff)
        {
            (_stream, _tiff) = (stream, tiff);
            PageCount = tiff.NumberOfDirectories();
            Pages = [.. Enumerable.Range(1, PageCount)];
        }

        public IReadOnlyList<int> Pages { get; }
        public int PageCount { get; }
        public string? Note => null;

        public SKBitmap Load(int page)
        {
            if (!_tiff.SetDirectory(checked((short)(page - 1)))) throw new JobException($"{page}쪽을 읽지 못했습니다.");
            int Field(TiffTag tag, int fallback) => _tiff.GetFieldDefaulted(tag)?[0].ToInt() ?? fallback;
            var width = Field(TiffTag.IMAGEWIDTH, 0);
            var height = Field(TiffTag.IMAGELENGTH, 0);
            if (width <= 0 || height <= 0) throw new JobException("TIFF 이미지의 크기가 올바르지 않습니다.");
            Bitmaps.RequireSize(width, height);
            if (!_tiff.RGBAImageOK(out _)) throw new JobException("지원하지 않는 TIFF 저장 방식입니다.");

            var orientation = Field(TiffTag.ORIENTATION, 1);
            if (orientation is < 1 or > 8) orientation = 1;
            // 저장된 순서 그대로 읽고, 방향은 다른 형식과 같은 방법으로 나중에 바로잡는다
            var stored = (Orientation)((orientation - 1) % 4 + 1);
            var raster = new int[width * height];
            if (!_tiff.ReadRGBAImageOriented(width, height, raster, stored, true))
            {
                throw new JobException("TIFF 이미지가 끝까지 저장되지 않았거나 손상되었습니다.");
            }

            var opaque = Field(TiffTag.EXTRASAMPLES, 0) == 0;
            using var profile = Profile();
            var info = new SKImageInfo(width, height, SKColorType.Rgba8888,
                opaque ? SKAlphaType.Opaque : SKAlphaType.Premul, profile ?? Bitmaps.Srgb);
            using var decoded = Bitmaps.Allocate(info);
            Marshal.Copy(raster, 0, decoded.GetPixels(), raster.Length);

            var converted = Bitmaps.Allocate(Bitmaps.Info(width, height, opaque));
            using (var pixels = decoded.PeekPixels())
            {
                if (!pixels.ReadPixels(converted.Info, converted.GetPixels(), converted.RowBytes))
                {
                    converted.Dispose();
                    throw new JobException("TIFF 이미지의 색을 변환하지 못했습니다.");
                }
            }
            return Bitmaps.Orient(converted, (SKEncodedOrigin)orientation);
        }

        private SKColorSpace? Profile()
        {
            var photometric = (Photometric)(_tiff.GetField(TiffTag.PHOTOMETRIC)?[0].ToInt() ?? 0);
            if (photometric is not (Photometric.RGB or Photometric.YCBCR or Photometric.PALETTE)) return null;
            return _tiff.GetField(TiffTag.ICCPROFILE) is [_, var bytes, ..] ? SKColorSpace.CreateIcc(bytes.ToByteArray()) : null;
        }

        public void Dispose()
        {
            _tiff.Dispose();
            _stream.Dispose();
        }
    }

    /// <summary>기본 처리기는 콘솔에 쓴다. 실패는 결과에 남기므로 끈다.</summary>
    private sealed class Quiet : TiffErrorHandler
    {
        public override void ErrorHandler(Tiff tif, string method, string format, params object[] args) { }
        public override void ErrorHandlerExt(Tiff tif, object clientData, string method, string format, params object[] args) { }
        public override void WarningHandler(Tiff tif, string method, string format, params object[] args) { }
        public override void WarningHandlerExt(Tiff tif, object clientData, string method, string format, params object[] args) { }
    }
}

using PDFtoImage;
using PDFtoImage.Exceptions;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Sources;

/// <param name="WasWrong">방금 넣은 암호가 틀렸으면 true.</param>
public sealed record PasswordRequest(string Path, bool WasWrong);

public sealed record PdfOptions
{
    public int Dpi { get; init; } = 200;
    public PageRange Pages { get; init; } = PageRange.All;

    /// <summary>암호가 걸린 파일을 만나면 부른다. null을 돌려주면 그 파일을 넘어간다. 한 번에 하나씩만 부른다.</summary>
    public Func<PasswordRequest, CancellationToken, Task<string?>>? AskPassword { get; init; }
}

/// <summary>PDF의 각 쪽을 이미지로 그린다. 주석과 양식에 적힌 내용도 함께 그린다.</summary>
#pragma warning disable CA1416 // 지원하는 운영체제(Windows, Linux)에서만 실행한다
public sealed class PdfReader(PdfOptions options) : ISourceReader
{
    // 같은 암호를 쓰는 파일이 많을 때 한 번만 묻는다. 메모리에만 두고 작업이 끝나면 사라진다.
    private readonly List<string> _known = [];
    private readonly Lock _asking = new();

    public bool CanRead(string path) => Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    public IImageSource Open(string path, CancellationToken cancellation)
    {
        var stream = FileAccessor.Open(path);
        try
        {
            var (count, password) = Unlock(path, stream, cancellation);
            var pages = options.Pages.Select(count);
            if (pages.Count == 0) throw new JobException($"고른 쪽이 없습니다. 이 PDF는 {count}쪽까지 있습니다.");
            return new Source(stream, password, count, pages, options.Dpi);
        }
        catch (PdfException e) when (e is PdfInvalidFormatException or PdfCannotOpenFileException or PdfUnknownException)
        {
            stream.Dispose();
            throw new JobException("PDF를 읽을 수 없습니다. 파일이 손상되었거나 다른 형식입니다.", e);
        }
        catch (PdfUnsupportedSecuritySchemeException e)
        {
            stream.Dispose();
            throw new JobException("지원하지 않는 방식으로 보호된 PDF입니다.", e);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private (int Count, string? Password) Unlock(string path, Stream stream, CancellationToken cancellation)
    {
        if (TryCount(stream, null) is { } open) return (open, null);
        lock (_asking)
        {
            foreach (var known in _known)
            {
                if (TryCount(stream, known) is { } count) return (count, known);
            }
            for (var wrong = false; ; wrong = true)
            {
                cancellation.ThrowIfCancellationRequested();
                var password = options.AskPassword?.Invoke(new(path, wrong), cancellation).GetAwaiter().GetResult();
                cancellation.ThrowIfCancellationRequested();
                if (password is null)
                {
                    throw new JobException(wrong ? "암호가 맞지 않아 건너뛰었습니다." : "암호가 필요한 PDF입니다.");
                }
                if (TryCount(stream, password) is not { } count) continue;
                _known.Add(password);
                return (count, password);
            }
        }
    }

    private static int? TryCount(Stream stream, string? password)
    {
        try
        {
            stream.Position = 0;
            return Conversion.GetPageCount(stream, leaveOpen: true, password);
        }
        catch (PdfPasswordProtectedException)
        {
            return null;
        }
    }

    private sealed class Source(Stream stream, string? password, int count, IReadOnlyList<int> pages, int dpi) : IImageSource
    {
        public IReadOnlyList<int> Pages => pages;
        public int PageCount => count;
        public string? Note => null;

        public SKBitmap Load(int page)
        {
            stream.Position = 0;
            var size = Conversion.GetPageSize(stream, page - 1, leaveOpen: true, password);
            Bitmaps.RequireSize((long)(size.Width * dpi / 72), (long)(size.Height * dpi / 72), "해상도(DPI)를 낮추세요.");
            stream.Position = 0;
            return Conversion.ToImage(stream, page - 1, leaveOpen: true, password,
                new(Dpi: dpi, WithAnnotations: true, WithFormFill: true, BackgroundColor: SKColors.White));
        }

        public void Dispose() => stream.Dispose();
    }
}
#pragma warning restore CA1416

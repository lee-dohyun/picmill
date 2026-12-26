using PicMill.Core.Jobs;

namespace PicMill.Core.Sources;

public static class SourceReaders
{
    /// <summary>지원하는 모든 형식의 읽기 도구. 작업마다 새로 만든다.</summary>
    public static IReadOnlyList<ISourceReader> Create(PdfOptions pdf) => [new PdfReader(pdf), new SkiaReader(), new TiffReader()];
}

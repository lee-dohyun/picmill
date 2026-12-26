using PicMill.Core.Output;
using SkiaSharp;

namespace PicMill.Core.Jobs;

/// <summary>처리할 파일 하나. <paramref name="Folder"/>는 폴더째 넣었을 때 유지할 상대 폴더이고, 없으면 빈 문자열이다.</summary>
public sealed record JobItem(string Path, string Folder = "");

/// <summary>열어 둔 원본 파일. 쪽은 필요할 때 하나씩 읽는다.</summary>
public interface IImageSource : IDisposable
{
    /// <summary>처리할 쪽 번호(1부터). 이미지 파일은 1 하나다.</summary>
    IReadOnlyList<int> Pages { get; }

    /// <summary>원본의 전체 쪽수. 파일 이름의 쪽 번호 자릿수를 정한다.</summary>
    int PageCount { get; }

    /// <summary>사용자가 알아야 할 점. 없으면 null.</summary>
    string? Note { get; }

    /// <summary>쪽 하나를 sRGB 색으로 읽는다. 돌려준 이미지는 호출한 쪽에서 정리한다.</summary>
    SKBitmap Load(int page);
}

public interface ISourceReader
{
    bool CanRead(string path);

    IImageSource Open(string path, CancellationToken cancellation);
}

/// <summary>이미지를 바꾸는 단계. 단계 사이에는 파일로 저장하지 않고 메모리의 이미지를 그대로 넘긴다.</summary>
public interface IImageStep
{
    /// <summary>새 이미지를 돌려준다. 받은 이미지는 정리하지 않는다.</summary>
    SKBitmap Apply(SKBitmap image);
}

public interface IImageEncoder
{
    /// <summary>점을 포함한 확장자. 예: .png</summary>
    string Extension { get; }

    void Encode(SKBitmap image, Stream output);
}

public sealed record JobOptions
{
    public required IReadOnlyList<ISourceReader> Readers { get; init; }
    public IReadOnlyList<IImageStep> Steps { get; init; } = [];
    public required IImageEncoder Encoder { get; init; }
    public required OutputOptions Output { get; init; }

    /// <summary>동시에 처리할 파일 수. 큰 사진 여러 장이 메모리를 다 쓰지 않게 4개까지만 기본으로 쓴다.</summary>
    public int Parallelism { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 4);
}

public enum ItemStatus
{
    Succeeded,
    /// <summary>같은 이름의 파일이 이미 있어 새로 저장한 파일이 없다.</summary>
    Skipped,
    Failed,
    Canceled,
}

/// <param name="Message">실패하거나 건너뛴 이유, 또는 성공했지만 알아야 할 점.</param>
public sealed record ItemResult(JobItem Item, ItemStatus Status, IReadOnlyList<string> Outputs, string? Message = null);

public abstract record JobEvent(int Index);

/// <summary>파일 하나에서 <paramref name="Done"/>쪽까지 끝났다. 시작할 때 0으로 한 번 온다.</summary>
public sealed record PageProgress(int Index, int Done, int Total) : JobEvent(Index);

public sealed record ItemFinished(int Index, ItemResult Result) : JobEvent(Index);

/// <summary>사용자에게 그대로 보여 줄 수 있는 실패 이유.</summary>
public sealed class JobException(string message, Exception? inner = null) : Exception(message, inner);

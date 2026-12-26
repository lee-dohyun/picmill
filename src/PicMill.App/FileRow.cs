using System.ComponentModel;
using PicMill.Core.Jobs;

namespace PicMill.App;

public enum RowState
{
    Waiting,
    Running,
    Succeeded,
    Skipped,
    Failed,
    Canceled,
}

/// <summary>목록의 한 줄.</summary>
public sealed class FileRow(JobItem item) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public JobItem Item { get; } = item;
    public string Name { get; } = Path.GetFileName(item.Path);
    public string Folder { get; } = Path.GetDirectoryName(item.Path) ?? "";
    public RowState State { get; private set; }
    public string Status { get; private set; } = "대기";

    /// <summary>실패한 이유처럼 이름 아래에 보여 줄 말. 없으면 폴더를 보여 준다.</summary>
    public string? Message { get; private set; }
    public string Detail => Message ?? Folder;
    public bool IsFailed => State == RowState.Failed;
    public bool IsSucceeded => State == RowState.Succeeded;

    public void Reset() => Set(RowState.Waiting, "대기", null);

    public void Progress(PageProgress p) =>
        Set(RowState.Running, p.Total > 1 ? $"{p.Done}/{p.Total}쪽" : "처리 중", null);

    public void Finish(ItemResult result)
    {
        var (state, status) = result.Status switch
        {
            ItemStatus.Succeeded => (RowState.Succeeded, result.Outputs.Count > 1 ? $"완료 · {result.Outputs.Count}장" : "완료"),
            ItemStatus.Skipped => (RowState.Skipped, "건너뜀"),
            ItemStatus.Failed => (RowState.Failed, "실패"),
            _ => (RowState.Canceled, "취소됨"),
        };
        Set(state, status, result.Message);
    }

    private void Set(RowState state, string status, string? message)
    {
        (State, Status, Message) = (state, status, message);
        // 이름을 비우면 모든 속성이 바뀌었다는 뜻이다
        PropertyChanged?.Invoke(this, new(null));
    }
}

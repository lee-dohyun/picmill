using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Collections;
using Avalonia.Threading;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using PicMill.Core.Output;
using PicMill.Core.Sources;
using SkiaSharp;

namespace PicMill.App;

/// <summary>기본 화면의 상태와 동작. 화면 스레드에서만 쓴다.</summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private static readonly int[] DpiValues = [96, 150, 200, 300, 600];

    private readonly HashSet<string> _paths = new(FileCollector.PathComparer);
    private readonly ConcurrentQueue<JobEvent> _events = new();
    private CancellationTokenSource? _cancel;
    private double[] _fractions = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>암호가 걸린 PDF를 만나면 화면 스레드에서 부른다.</summary>
    public Func<PasswordRequest, CancellationToken, Task<string?>>? AskPassword { get; set; }

    // 파일 목록

    public AvaloniaList<FileRow> Files { get; } = [];
    public IReadOnlyList<FileRow> VisibleFiles => OnlyFailed ? [.. Files.Where(f => f.IsFailed)] : Files;
    public bool IsEmpty => Files.Count == 0;
    public string FileCount => IsAdding ? "파일을 찾는 중…" : $"파일 {Files.Count:N0}개";
    public string? AddMessage { get; private set => Set(ref field, value); }
    public bool IsAdding { get; private set { Set(ref field, value); Refresh(); } }

    // 설정

    public int FormatIndex { get; set { Set(ref field, value); Refresh(); } }
    public ImageFormat Format => (ImageFormat)FormatIndex;
    public bool ShowQuality => Format != ImageFormat.Png;
    public bool ShowBackground => Format == ImageFormat.Jpeg;
    public int Quality { get; set => Set(ref field, value); } = 90;

    /// <summary>0 흰색, 1 검은색, 2 직접 입력</summary>
    public int BackgroundIndex { get; set { Set(ref field, value); Refresh(); } }
    public bool IsCustomBackground => BackgroundIndex == 2;
    public string BackgroundText { get; set { Set(ref field, value); Refresh(); } } = "#FFFFFF";

    public int DpiIndex { get; set => Set(ref field, value); } = Array.IndexOf(DpiValues, 200);
    public string PageText { get; set { Set(ref field, value); Refresh(); } } = "";

    /// <summary>0 정한 폴더, 1 원본이 있는 폴더</summary>
    public int LocationIndex { get; set { Set(ref field, value); Refresh(); } }
    public bool IsFixedFolder => LocationIndex == 0;
    public string OutputFolder { get; set { Set(ref field, value); Refresh(); } } = DefaultFolder();
    public bool KeepFolders { get; set => Set(ref field, value); } = true;
    public string NameText { get; set { Set(ref field, value); Refresh(); } } = NameTemplate.Default;
    public int ExistingIndex { get; set => Set(ref field, value); }

    public string NamePreview
    {
        get
        {
            var name = Files.Count > 0 ? Path.GetFileNameWithoutExtension(Files[0].Name) : "사진";
            return $"예: {NameTemplate.Format(Template, name, 1, 1, 1, Math.Max(1, Files.Count))}{new ImageEncoder(new(Format)).Extension}";
        }
    }

    /// <summary>시작할 수 없는 이유. 없으면 null.</summary>
    public string? SettingError =>
        !PageRange.TryParse(PageText, out _) ? "쪽 범위는 1-3, 5처럼 적어 주세요."
        : ShowBackground && IsCustomBackground && !TryBackground(out _) ? "배경색은 #RRGGBB로 적어 주세요."
        : IsFixedFolder && !Path.IsPathFullyQualified(OutputFolder) ? "저장할 폴더를 골라 주세요."
        : null;

    // 진행 상황과 결과

    public bool IsRunning { get; private set { Set(ref field, value); Refresh(); } }
    public bool IsEditable => !IsRunning;
    public bool CanStart => !IsRunning && !IsAdding && !IsEmpty && SettingError is null;
    public bool IsFinished { get; private set { Set(ref field, value); Refresh(); } }
    public string StartText => IsFinished ? "다시 변환" : "변환 시작";
    public double Progress { get; private set => Set(ref field, value); }
    public string ProgressText { get; private set => Set(ref field, value); } = "";
    public string Summary { get; private set => Set(ref field, value); } = "";
    public bool HasFailures { get; private set => Set(ref field, value); }
    public bool OnlyFailed { get; set { Set(ref field, value); Changed(nameof(VisibleFiles)); } }

    /// <summary>결과가 저장된 폴더. 저장한 파일이 없으면 null.</summary>
    public string? ResultFolder { get; private set { Set(ref field, value); Changed(nameof(HasResultFolder)); } }
    public bool HasResultFolder => ResultFolder is not null;

    /// <summary>파일과 폴더를 목록에 더한다. 작업이 끝난 뒤라면 새 목록을 시작한다.</summary>
    public async Task AddAsync(IReadOnlyList<string> paths)
    {
        if (IsRunning || IsAdding || paths.Count == 0) return;
        if (IsFinished) Clear();
        IsAdding = true;
        try
        {
            // 폴더가 크거나 네트워크에 있으면 오래 걸린다
            var found = await Task.Run(() => FileCollector.Collect(paths, SourceReaders.Create(new())));
            Files.AddRange(found.Items.Where(i => _paths.Add(i.Path)).Select(i => new FileRow(i)));
            var notes = new[]
            {
                found.Unsupported > 0 ? $"지원하지 않는 파일 {found.Unsupported:N0}개를 뺐습니다." : null,
                found.Unreadable > 0 ? $"폴더 {found.Unreadable:N0}개를 열지 못했습니다." : null,
            };
            AddMessage = string.Join(" ", notes.Where(n => n is not null));
        }
        finally
        {
            IsAdding = false;
        }
    }

    public void Remove(IEnumerable<FileRow> rows)
    {
        if (IsRunning) return;
        var removed = rows.ToHashSet();
        foreach (var row in removed) _paths.Remove(row.Item.Path);
        // 하나씩 지우면 파일이 많을 때 화면이 멈춘다
        var left = Files.Where(f => !removed.Contains(f)).ToList();
        Files.Clear();
        Files.AddRange(left);
        if (IsEmpty) Clear();
        Changed(nameof(VisibleFiles));
        Refresh();
    }

    public void Clear()
    {
        if (IsRunning) return;
        Files.Clear();
        _paths.Clear();
        AddMessage = null;
        ForgetResult();
    }

    public void Cancel()
    {
        if (_cancel is null) return;
        ProgressText = "취소하는 중…";
        _cancel.Cancel();
    }

    public async Task StartAsync()
    {
        if (!CanStart) return;
        ForgetResult();
        foreach (var row in Files) row.Reset();
        _fractions = new double[Files.Count];
        _events.Clear();
        _done = 0;
        using var cancel = _cancel = new CancellationTokenSource();
        IsRunning = true;
        ShowProgress();
        // 알림마다 화면을 고치면 작은 파일이 많을 때 화면이 멈춘다. 모아서 1초에 열 번만 고친다.
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (_, _) => Drain());
        timer.Start();
        IReadOnlyList<ItemResult> results;
        try
        {
            results = await JobRunner.RunAsync([.. Files.Select(f => f.Item)], CreateOptions(), _events.Enqueue, cancel.Token);
        }
        finally
        {
            timer.Stop();
            _cancel = null;
            Drain();
            IsRunning = false;
        }
        ShowResult(results);
    }

    private int _done;

    private void Drain()
    {
        // 한 줄에 여러 번 바뀌어도 마지막 상태만 그린다
        var latest = new Dictionary<int, JobEvent>();
        while (_events.TryDequeue(out var e)) latest[e.Index] = e;
        if (latest.Count == 0) return;
        foreach (var (index, e) in latest)
        {
            if (e is ItemFinished finished)
            {
                Files[index].Finish(finished.Result);
                _fractions[index] = 1;
                _done++;
            }
            else if (e is PageProgress page)
            {
                Files[index].Progress(page);
                _fractions[index] = (double)page.Done / page.Total;
            }
        }
        ShowProgress();
    }

    private void ShowProgress()
    {
        Progress = 100 * _fractions.Sum() / Math.Max(1, _fractions.Length);
        if (_cancel is { IsCancellationRequested: true }) return;
        ProgressText = $"{_done:N0} / {Files.Count:N0} 완료 · {Files.Count - _done:N0}개 남음";
    }

    private void ShowResult(IReadOnlyList<ItemResult> results)
    {
        int Count(ItemStatus status) => results.Count(r => r.Status == status);
        var parts = new List<string> { $"성공 {Count(ItemStatus.Succeeded):N0}개", $"실패 {Count(ItemStatus.Failed):N0}개" };
        if (Count(ItemStatus.Skipped) is > 0 and var skipped) parts.Add($"건너뜀 {skipped:N0}개");
        if (Count(ItemStatus.Canceled) is > 0 and var canceled) parts.Add($"취소 {canceled:N0}개");
        Summary = string.Join(" · ", parts);
        var saved = results.FirstOrDefault(r => r.Outputs.Count > 0)?.Outputs[0];
        ResultFolder = saved is null ? null : IsFixedFolder ? OutputFolder : Path.GetDirectoryName(saved);
        HasFailures = Count(ItemStatus.Failed) > 0;
        OnlyFailed = HasFailures;
        IsFinished = true;
    }

    private void ForgetResult()
    {
        IsFinished = false;
        HasFailures = false;
        OnlyFailed = false;
        ResultFolder = null;
        Summary = "";
    }

    private JobOptions CreateOptions()
    {
        PageRange.TryParse(PageText, out var pages);
        TryBackground(out var background);
        var ask = AskPassword;
        return new()
        {
            Readers = SourceReaders.Create(new()
            {
                Dpi = DpiValues[DpiIndex],
                Pages = pages,
                AskPassword = ask is null ? null : (request, cancellation) =>
                    Dispatcher.UIThread.InvokeAsync(() => ask(request, cancellation)),
            }),
            Encoder = new ImageEncoder(new(Format, Quality, background)),
            Output = new()
            {
                Directory = IsFixedFolder ? OutputFolder : null,
                KeepFolders = KeepFolders,
                NameTemplate = Template,
                ExistingFile = (ExistingFile)ExistingIndex,
            },
        };
    }

    private string Template => string.IsNullOrWhiteSpace(NameText) ? NameTemplate.Default : NameText;

    private bool TryBackground(out SKColor color)
    {
        color = BackgroundIndex == 1 ? SKColors.Black : SKColors.White;
        if (!IsCustomBackground) return true;
        var text = BackgroundText.Trim().TrimStart('#');
        return text.Length == 6 && SKColor.TryParse(text, out color);
    }

    private static string DefaultFolder()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (pictures.Length == 0) pictures = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(pictures, "PicMill");
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed(name);
    }

    /// <summary>다른 값에서 계산하는 속성을 다시 읽게 한다.</summary>
    private void Refresh()
    {
        foreach (var name in new[]
        {
            nameof(IsEmpty), nameof(FileCount), nameof(ShowQuality), nameof(ShowBackground), nameof(IsCustomBackground),
            nameof(IsFixedFolder), nameof(NamePreview), nameof(SettingError), nameof(IsEditable), nameof(CanStart), nameof(StartText),
        }) Changed(name);
    }

    private void Changed(string? name) => PropertyChanged?.Invoke(this, new(name));
}

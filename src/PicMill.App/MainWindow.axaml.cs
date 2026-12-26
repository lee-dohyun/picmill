using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PicMill.Core.Sources;

namespace PicMill.App;

public partial class MainWindow : Window
{
    private bool _closeWhenDone;
    private bool _skipLocked;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = Model;
        // 문제를 알릴 때 버전을 적을 수 있게 창 제목에 보여 준다
        Title = $"PicMill {typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}";
        Model.AskPassword = async (request, cancellation) =>
        {
            if (_skipLocked) return null;
            (var password, _skipLocked) = await PasswordDialog.AskAsync(this, request, cancellation);
            return password;
        };

        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, (_, e) =>
        {
            var accepted = Model.IsEditable && e.DataTransfer.Contains(DataFormat.File);
            e.DragEffects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
            DropArea.Classes.Set("over", accepted);
        });
        DragDrop.AddDragLeaveHandler(this, (_, _) => DropArea.Classes.Set("over", false));
        DragDrop.AddDropHandler(this, async (_, e) =>
        {
            DropArea.Classes.Set("over", false);
            await AddAsync(e.DataTransfer.TryGetFiles() ?? []);
        });
    }

    internal MainViewModel Model { get; } = new();

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Model.IsRunning) return;
        // 바로 닫으면 만들다 만 파일이 남는다. 취소가 끝난 뒤에 닫는다.
        e.Cancel = true;
        if (_closeWhenDone) return;
        _closeWhenDone = true;
        Model.Cancel();
        while (Model.IsRunning) await Task.Delay(50);
        Close();
    }

    private Task AddAsync(IEnumerable<IStorageItem> items) =>
        Model.AddAsync([.. items.Select(i => i.TryGetLocalPath()).OfType<string>()]);

    private async void AddFiles(object? sender, RoutedEventArgs e) =>
        await AddAsync(await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = "변환할 파일 고르기",
            AllowMultiple = true,
            FileTypeFilter = [new("PDF와 이미지") { Patterns = [.. SourceReaders.Extensions.Select(x => "*" + x)] }],
        }));

    private async void AddFolder(object? sender, RoutedEventArgs e) =>
        await AddAsync(await StorageProvider.OpenFolderPickerAsync(new() { Title = "변환할 폴더 고르기", AllowMultiple = true }));

    private async void ChooseFolder(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "저장할 폴더 고르기" });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) Model.OutputFolder = path;
    }

    private void ClearFiles(object? sender, RoutedEventArgs e) => Model.Clear();

    private void FileListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete) Model.Remove(FileList.SelectedItems!.OfType<FileRow>().ToList());
    }

    private void InsertToken(object? sender, RoutedEventArgs e)
    {
        var token = (string)((Button)sender!).Tag!;
        var text = NameBox.Text ?? "";
        var at = Math.Clamp(NameBox.CaretIndex, 0, text.Length);
        NameBox.Text = text.Insert(at, token);
        NameBox.CaretIndex = at + token.Length;
        NameBox.Focus();
    }

    private async void StartJob(object? sender, RoutedEventArgs e)
    {
        _skipLocked = false;
        await Model.StartAsync();
    }

    private void CancelJob(object? sender, RoutedEventArgs e) => Model.Cancel();

    private async void OpenResultFolder(object? sender, RoutedEventArgs e)
    {
        if (Model.ResultFolder is { } folder) await Launcher.LaunchDirectoryInfoAsync(new(folder));
    }
}

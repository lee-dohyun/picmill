using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PicMill.App.Tests;
using SkiaSharp;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace PicMill.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class MainWindowTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("picmill-ui-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [AvaloniaFact]
    public void 처음_화면이_그려진다()
    {
        var window = Open();
        Assert.False(window.Model.CanStart);
        Shot(window, "1-empty");
        window.Close();
    }

    [AvaloniaFact]
    public async Task 파일과_폴더를_끌어다_놓으면_목록에_들어간다()
    {
        var window = Open();
        Images("사진/여행", 3);
        await File.WriteAllTextAsync(Path.Combine(_root, "사진", "메모.txt"), "", TestContext.Current.CancellationToken);
        var single = Image("하나.png");

        using var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFolderFromPathAsync(Path.Combine(_root, "사진")))!));
        data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(single))!));
        window.DragDrop(new(200, 200), RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(new(200, 200), RawDragEventType.DragOver, data, DragDropEffects.Copy);
        window.DragDrop(new(200, 200), RawDragEventType.Drop, data, DragDropEffects.Copy);
        await Until(() => window.Model.Files.Count == 4 && !window.Model.IsAdding);

        Assert.Equal("지원하지 않는 파일 1개를 뺐습니다.", window.Model.AddMessage);
        // 같은 파일을 또 넣어도 늘지 않는다
        await window.Model.AddAsync([single]);
        Assert.Equal(4, window.Model.Files.Count);
        window.Close();
    }

    [AvaloniaFact]
    public async Task 변환이_끝나면_개수와_실패한_이유와_폴더_열기가_보인다()
    {
        var window = Open();
        Images("사진", 5);
        await File.WriteAllTextAsync(Path.Combine(_root, "사진", "손상.jpg"), "이미지가 아님", TestContext.Current.CancellationToken);
        await window.Model.AddAsync([Path.Combine(_root, "사진")]);
        window.Model.FormatIndex = 1;
        Shot(window, "2-ready");

        Click(window, "StartButton");
        Assert.True(window.FindControl<Button>("CancelButton")!.IsVisible);
        await Until(() => window.Model.IsFinished);
        Shot(window, "3-finished");

        Assert.Equal("성공 5개 · 실패 1개", window.Model.Summary);
        var failed = Assert.Single(window.Model.VisibleFiles);
        Assert.Equal("손상.jpg", failed.Name);
        Assert.Contains("손상되었거나", failed.Detail);
        Assert.True(window.FindControl<Button>("OpenFolderButton")!.IsVisible);
        Assert.Equal(5, Directory.GetFiles(Path.Combine(_root, "결과", "사진"), "*.jpg").Length);
        window.Close();
    }

    [AvaloniaFact]
    public async Task 파일_500개를_넣어도_화면이_멈추지_않고_취소할_수_있다()
    {
        var window = Open();
        Images("많음", 500, 400);
        using var latency = new UiLatency();
        await window.Model.AddAsync([Path.Combine(_root, "많음")]);
        Assert.Equal(500, window.Model.Files.Count);

        Click(window, "StartButton");
        await Until(() => window.Model.Progress > 10);
        Assert.Contains("남음", window.Model.ProgressText);
        Shot(window, "4-running");
        Click(window, "CancelButton");
        await Until(() => window.Model.IsFinished);
        var longest = latency.Stop();
        Shot(window, "5-canceled");

        TestContext.Current.TestOutputHelper?.WriteLine($"{window.Model.Summary}, 최대 {longest}ms");
        Assert.Contains("취소", window.Model.Summary);
        var done = window.Model.Files.Count(f => f.State == RowState.Succeeded);
        Assert.InRange(done, 1, 499);
        Assert.Equal(done, Directory.GetFiles(Path.Combine(_root, "결과"), "*", SearchOption.AllDirectories).Length);
        Assert.True(longest < 1000, $"화면이 {longest}ms 동안 멈춤");
        window.Close();
    }

    [AvaloniaFact]
    public async Task 암호가_걸린_PDF는_암호를_묻는다()
    {
        var window = Open();
        foreach (var name in new[] { "1.pdf", "2.pdf" }) File.Copy(Path.Combine(AppContext.BaseDirectory, "password.pdf"), Path.Combine(_root, name));
        await window.Model.AddAsync([Path.Combine(_root, "1.pdf"), Path.Combine(_root, "2.pdf")]);

        Click(window, "StartButton");
        var dialog = await Dialog(window);
        dialog.FindControl<TextBox>("PasswordBox")!.Text = "틀림";
        Shot(dialog, "6-password");
        Click(dialog, "ConfirmButton");
        await Until(() => window.OwnedWindows.Count == 1 && window.OwnedWindows[0] != dialog);
        dialog = await Dialog(window);
        Assert.Contains("맞지 않습니다", dialog.FindControl<TextBlock>("Question")!.Text);
        dialog.FindControl<TextBox>("PasswordBox")!.Text = "1234";
        Click(dialog, "ConfirmButton");
        await Until(() => window.Model.IsFinished);

        Assert.Equal("성공 2개 · 실패 0개", window.Model.Summary);
        window.Close();
    }

    [AvaloniaFact]
    public async Task 작업_중에_창을_닫으면_정리한_뒤_닫힌다()
    {
        var window = Open();
        Images("많음", 200, 400);
        await window.Model.AddAsync([Path.Combine(_root, "많음")]);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        Click(window, "StartButton");
        await Until(() => window.Model.Progress > 0);

        window.Close();
        Assert.False(closed);
        await Until(() => closed);

        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(_root, ".picmill*", SearchOption.AllDirectories));
    }

    [AvaloniaFact]
    public async Task 잘못된_설정이면_이유를_보여_주고_시작하지_않는다()
    {
        var window = Open();
        await window.Model.AddAsync([Image("a.png")]);
        Assert.True(window.Model.CanStart);
        window.Model.PageText = "3-1";
        Assert.False(window.Model.CanStart);
        Assert.Contains("쪽 범위", window.Model.SettingError);
        window.Model.PageText = "";
        window.Model.FormatIndex = 1;
        window.Model.BackgroundIndex = 2;
        window.Model.BackgroundText = "빨강";
        Assert.Contains("배경색", window.Model.SettingError);
        // JPG가 아니면 배경색을 쓰지 않는다
        window.Model.FormatIndex = 0;
        Assert.True(window.Model.CanStart);
        window.Model.OutputFolder = "";
        Assert.False(window.Model.CanStart);
        window.Model.LocationIndex = 1;
        Assert.True(window.Model.CanStart);
        window.Close();
    }

    private MainWindow Open()
    {
        var window = new MainWindow();
        window.Model.OutputFolder = Path.Combine(_root, "결과");
        window.Show();
        return window;
    }

    private static void Click(Window window, string name)
    {
        var button = window.FindControl<Button>(name)!;
        Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, $"{name}을 누를 수 없음");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static async Task<PasswordDialog> Dialog(Window owner)
    {
        await Until(() => owner.OwnedWindows.Count > 0);
        return Assert.IsType<PasswordDialog>(owner.OwnedWindows[0]);
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; !condition(); i++)
        {
            Assert.True(i < 3000, "30초 안에 끝나지 않음");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private void Images(string folder, int count, int size = 16)
    {
        var first = Image($"{folder}/사진 1.png", size);
        for (var i = 2; i <= count; i++) File.Copy(first, Path.Combine(_root, folder, $"사진 {i}.png"));
    }

    private string Image(string name, int size = 16)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var image = new SKBitmap(size, size);
        image.Erase(SKColors.CornflowerBlue);
        using var stream = File.Create(path);
        Assert.True(image.Encode(stream, SKEncodedImageFormat.Png, 100));
        return path;
    }

    private static void Shot(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var directory = Environment.GetEnvironmentVariable("PICMILL_SCREENSHOTS") ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
    }
}

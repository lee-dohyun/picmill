using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using PicMill.App.Tests;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace PicMill.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class MainWindowTests
{
    [AvaloniaFact]
    public void 기본_화면이_그려진다()
    {
        var window = new MainWindow();
        window.Show();
        window.FindControl<TextBox>("InputBox")!.Text = "한글 표시 확인";

        var frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        Assert.Equal("일부러 틀린 제목", window.Title);
        var directory = Environment.GetEnvironmentVariable("PICMILL_SCREENSHOTS") ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, "main-window.png"), PngBitmapEncoderOptions.Default);
        window.Close();
    }
}

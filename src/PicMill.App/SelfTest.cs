using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PicMill.Core;

namespace PicMill.App;

/// <summary><c>PicMill --self-test 폴더</c>: 라이브러리와 실제 창을 확인하고 report.json을 남긴 뒤 종료한다.</summary>
internal static class SelfTest
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string? OutputDirectory { get; set; }

    public static void Attach(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var window = desktop.MainWindow!;
        window.Opened += async (_, _) =>
        {
            var directory = OutputDirectory!;
            var exitCode = 1;
            try
            {
                var results = (await Task.Run(() => LibraryCheck.Run(directory))).ToList();
                // 창이 실제로 그려질 시간을 준다
                await Task.Delay(500);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                results.Add(LibraryCheck.Measure("창 표시", () => Capture(window, Path.Combine(directory, "window.png"))));
                results.Add(await ConvertAsync((MainWindow)window, directory));

                var report = new
                {
                    os = RuntimeInformation.OSDescription,
                    architecture = RuntimeInformation.ProcessArchitecture.ToString(),
                    package = PackageIdentity(),
                    peakMemoryMb = Process.GetCurrentProcess().PeakWorkingSet64 / 1048576,
                    passed = results.All(r => r.Passed),
                    results,
                };
                await File.WriteAllTextAsync(Path.Combine(directory, "report.json"), JsonSerializer.Serialize(report, Json));
                exitCode = report.passed ? 0 : 1;
            }
            finally
            {
                desktop.Shutdown(exitCode);
            }
        };
    }

    /// <summary>기본 화면에서 파일 500개를 실제로 변환하며 화면이 멈추는 시간을 잰다.</summary>
    private static async Task<CheckResult> ConvertAsync(MainWindow window, string directory)
    {
        const int FileCount = 500;
        const string Name = "화면에서 파일 500개 변환";
        var watch = Stopwatch.StartNew();
        try
        {
            var input = Directory.CreateDirectory(Path.Combine(directory, "input", "사진")).FullName;
            await Task.Run(() =>
            {
                File.Copy(Path.Combine(directory, "sample.pdf"), Path.Combine(input, "문서.pdf"));
                File.WriteAllText(Path.Combine(input, "손상된 사진.jpg"), "이미지가 아님");
                for (var i = 3; i <= FileCount; i++) File.Copy(Path.Combine(directory, "cropped.jpg"), Path.Combine(input, $"사진 {i}.jpg"));
            });
            var model = window.Model;
            model.OutputFolder = Path.Combine(directory, "output");
            watch.Restart();
            using var latency = new UiLatency();
            await model.AddAsync([Path.GetDirectoryName(input)!]);
            var job = model.StartAsync();
            await Task.Delay(700);
            Capture(window, Path.Combine(directory, "window-running.png"));
            await job;
            var elapsed = watch.ElapsedMilliseconds;
            var longest = latency.Stop();
            await Task.Delay(300);
            Capture(window, Path.Combine(directory, "window-finished.png"));

            var files = Directory.GetFiles(model.OutputFolder, "*", SearchOption.AllDirectories).Length;
            var opened = await window.Launcher.LaunchDirectoryInfoAsync(new(model.ResultFolder!));
            var passed = model.Summary == "성공 499개 · 실패 1개" && files == FileCount - 2 + LibraryCheck.PageCount && longest < 500 && opened;
            return new(Name, passed, elapsed, $"{model.Summary}, 결과 {files}개, 화면이 멈춘 최대 시간 {longest}ms, 폴더 열기 {opened}");
        }
        catch (Exception e)
        {
            return new(Name, false, watch.ElapsedMilliseconds, e.ToString());
        }
    }

    private static string Capture(Window window, string path)
    {
        var handle = window.TryGetPlatformHandle();
        if (!window.IsVisible || handle is null || handle.Handle == 0) throw new InvalidOperationException("창이 열리지 않음");
        var size = PixelSize.FromSize(window.ClientSize, window.RenderScaling);
        using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96) * window.RenderScaling);
        bitmap.Render(window);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return $"{handle.HandleDescriptor}, {size}";
    }

    /// <summary>MSIX로 설치해 실행했으면 패키지 이름, 아니면 null.</summary>
    private static string? PackageIdentity()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var length = 0u;
        if (GetCurrentPackageFullName(ref length, null) != ErrorInsufficientBuffer) return null;
        var name = new char[length];
        return GetCurrentPackageFullName(ref length, name) == 0 ? new string(name, 0, (int)length - 1) : null;
    }

    private const int ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentPackageFullName(ref uint length, [Out] char[]? name);
}

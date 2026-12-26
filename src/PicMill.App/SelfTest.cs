using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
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

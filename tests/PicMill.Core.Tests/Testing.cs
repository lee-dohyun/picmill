using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using PicMill.Core.Output;
using PicMill.Core.Sources;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

/// <summary>테스트마다 새 폴더를 쓰고 끝나면 지운다.</summary>
public abstract class WorkspaceTest : IDisposable
{
    protected string Root { get; } = Directory.CreateTempSubdirectory("picmill-").FullName;
    protected string Output => Path.Combine(Root, "out");
    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Directory.Delete(Root, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    protected static void Log(string text) => TestContext.Current.TestOutputHelper?.WriteLine(text);

    protected string Save(string name, SKBitmap image, SKEncodedImageFormat format = SKEncodedImageFormat.Png, int quality = 95)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        Assert.True(image.Encode(stream, format, quality));
        return path;
    }

    protected string SaveColor(string name, SKColor color, int width = 8, int height = 8)
    {
        using var image = Solid(color, width, height);
        return Save(name, image);
    }

    protected static SKBitmap Solid(SKColor color, int width = 8, int height = 8)
    {
        var image = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888,
            color.Alpha == 255 ? SKAlphaType.Opaque : SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        image.Erase(color);
        return image;
    }

    protected JobOptions Options(
        ImageFormat format = ImageFormat.Png, OutputOptions? output = null, PdfOptions? pdf = null, SKColor? background = null) => new()
    {
        Readers = SourceReaders.Create(pdf ?? new()),
        Encoder = new ImageEncoder(new(format, 90, background)),
        Output = output ?? new() { Directory = Output },
    };

    protected static Task<IReadOnlyList<ItemResult>> Run(JobOptions options, params string[] paths) =>
        JobRunner.RunAsync([.. paths.Select(p => new JobItem(p))], options, cancellation: Token);

    protected static async Task<string> RunOne(JobOptions options, string path)
    {
        var result = Assert.Single(await Run(options, path));
        Assert.True(result.Status == ItemStatus.Succeeded, result.Message);
        return Assert.Single(result.Outputs);
    }

    protected string[] OutputNames() => !Directory.Exists(Output) ? [] :
        [.. Directory.EnumerateFiles(Output, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Output, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];

    protected static void AssertColor(SKColor expected, SKColor actual, int tolerance = 3)
    {
        Assert.True(
            Math.Abs(expected.Red - actual.Red) <= tolerance && Math.Abs(expected.Green - actual.Green) <= tolerance
            && Math.Abs(expected.Blue - actual.Blue) <= tolerance && Math.Abs(expected.Alpha - actual.Alpha) <= tolerance,
            $"기대 {expected}, 실제 {actual}");
    }

    protected static SKBitmap Noise(int width, int height)
    {
        var image = Solid(SKColors.White, width, height);
        using var canvas = new SKCanvas(image);
        using var shader = SKShader.CreatePerlinNoiseFractalNoise(0.05f, 0.05f, 4, 1);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawPaint(paint);
        return image;
    }

    protected string CreatePdf(string name, int pages, float width = 200, float height = 100, SKColor? color = null)
    {
        var path = Path.Combine(Root, name);
        using var stream = File.Create(path);
        using var document = SKDocument.CreatePdf(stream);
        using var paint = new SKPaint { Color = color ?? SKColors.Red };
        using var font = new SKFont(SKTypeface.Default, 14);
        for (var p = 1; p <= pages; p++)
        {
            var canvas = document.BeginPage(width, height);
            canvas.DrawRect(5, 5, 40, 40, paint);
            canvas.DrawText($"page {p}", 60, 40, SKTextAlign.Left, font, paint);
            document.EndPage();
        }
        document.Close();
        return path;
    }
}

internal sealed class InvertStep : IImageStep
{
    private int _count;
    public int Count => _count;

    public SKBitmap Apply(SKBitmap image)
    {
        Interlocked.Increment(ref _count);
        var result = new SKBitmap(image.Info);
        using var canvas = new SKCanvas(result);
        using var filter = SKColorFilter.CreateColorMatrix([-1, 0, 0, 0, 1, 0, -1, 0, 0, 1, 0, 0, -1, 0, 1, 0, 0, 0, 1, 0]);
        using var paint = new SKPaint { ColorFilter = filter };
        canvas.DrawBitmap(image, 0, 0, SKSamplingOptions.Default, paint);
        return result;
    }
}

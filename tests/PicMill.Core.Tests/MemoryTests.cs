using System.Diagnostics;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

/// <summary>프로세스 전체 메모리를 재므로 다른 테스트와 함께 돌리지 않는다.</summary>
[CollectionDefinition(nameof(MemoryTests), DisableParallelization = true)]
[Collection(nameof(MemoryTests))]
public class MemoryTests : WorkspaceTest
{
    [Fact]
    public async Task 이미지_1000장을_처리해도_메모리가_계속_늘지_않는다()
    {
        using (var photo = Noise(1000, 750)) Save("photo.jpg", photo, SKEncodedImageFormat.Jpeg, 85);
        var items = Enumerable.Repeat(new JobItem(Path.Combine(Root, "photo.jpg")), 1000).ToList();
        var samples = new List<(int Done, long Mb)>();
        var done = 0;
        var options = Options(ImageFormat.Jpeg, new() { Directory = Output, NameTemplate = "{number}" }) with { Steps = [new InvertStep()] };

        var results = await JobRunner.RunAsync(items, options, e =>
        {
            if (e is not ItemFinished) return;
            var n = Interlocked.Increment(ref done);
            if (n % 100 != 0) return;
            using var process = Process.GetCurrentProcess();
            lock (samples) samples.Add((n, process.WorkingSet64 / 1048576));
        }, Token);

        Log(string.Join(", ", samples.OrderBy(s => s.Done).Select(s => $"{s.Done}장 {s.Mb}MB")));
        Assert.All(results, r => Assert.Equal(ItemStatus.Succeeded, r.Status));
        // 한 장이 약 3MB다. 정리하지 않는 이미지가 있으면 500장 동안 1.5GB가 는다.
        var early = samples.Where(s => s.Done <= 300).Max(s => s.Mb);
        var late = samples.Where(s => s.Done >= 800).Max(s => s.Mb);
        Assert.True(late - early < 150, $"{early}MB → {late}MB");
    }

    [Fact]
    public async Task PDF_100쪽이_메모리를_계속_늘리지_않고_끝난다()
    {
        var pdf = CreatePdf("a.pdf", 100, 595, 842);
        var samples = new List<long>();
        var watch = Stopwatch.StartNew();
        var results = await JobRunner.RunAsync([new(pdf)], Options(ImageFormat.Jpeg), e =>
        {
            if (e is not PageProgress { Done: > 0 } p || p.Done % 10 != 0) return;
            using var process = Process.GetCurrentProcess();
            samples.Add(process.WorkingSet64 / 1048576);
        }, Token);

        Log($"{watch.ElapsedMilliseconds}ms, {string.Join(", ", samples)}MB");
        Assert.Equal(100, Assert.Single(results).Outputs.Count);
        // 한 쪽이 약 15MB다. 정리하지 않으면 70쪽 동안 1GB가 는다.
        Assert.True(samples[^1] - samples[2] < 150, string.Join(", ", samples));
    }
}

using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using PicMill.Core.Output;
using PicMill.Core.Sources;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

public class JobRunnerTests : WorkspaceTest
{
    [Fact]
    public async Task 손상된_파일이_있어도_나머지를_끝까지_처리한다()
    {
        var good = Enumerable.Range(1, 20).Select(i => SaveColor($"{i}.png", SKColors.Red)).ToList();
        var broken = Path.Combine(Root, "broken.png");
        await File.WriteAllTextAsync(broken, "이미지가 아님", Token);
        var truncated = Path.Combine(Root, "truncated.jpg");
        using (var photo = Noise(400, 300)) Save("whole.jpg", photo, SKEncodedImageFormat.Jpeg);
        await File.WriteAllBytesAsync(truncated, (await File.ReadAllBytesAsync(Path.Combine(Root, "whole.jpg"), Token))[..20_000], Token);
        var brokenPdf = Path.Combine(Root, "broken.pdf");
        await File.WriteAllTextAsync(brokenPdf, "%PDF-1.7 손상", Token);
        var brokenTiff = Path.Combine(Root, "broken.tif");
        await File.WriteAllTextAsync(brokenTiff, "II*", Token);
        var missing = Path.Combine(Root, "missing.png");
        string[] paths = [broken, .. good, truncated, brokenPdf, brokenTiff, missing];

        var results = await Run(Options(), paths);

        Assert.Equal(paths, results.Select(r => r.Item.Path));
        Assert.Equal(20, results.Count(r => r.Status == ItemStatus.Succeeded));
        var failed = results.Where(r => r.Status == ItemStatus.Failed).ToList();
        Assert.Equal([broken, truncated, brokenPdf, brokenTiff, missing], failed.Select(r => r.Item.Path));
        foreach (var f in failed) Log($"{Path.GetFileName(f.Item.Path)}: {f.Message}");
        // 원인을 모른다는 일반 문구가 아니라 각각의 이유가 나와야 한다
        Assert.All(failed, f => Assert.DoesNotContain("처리하지 못했습니다", f.Message));
        Assert.Equal(20, OutputNames().Length);
    }

    [Fact]
    public async Task 취소하면_새_파일을_시작하지_않고_만들다_만_파일을_남기지_않는다()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var reader = new FakeReader(pages: 5);
        var items = Enumerable.Range(1, 50).Select(i => new JobItem(Path.Combine(Root, $"{i}.fake"))).ToList();
        var finished = 0;
        var openedAtCancel = 0;

        var results = await JobRunner.RunAsync(
            items,
            Options() with { Readers = [reader], Parallelism = 3 },
            e =>
            {
                if (e is ItemFinished { Result.Status: ItemStatus.Succeeded }) Interlocked.Increment(ref finished);
                // 네 번째 파일이 여러 쪽 중 일부만 저장한 순간에 취소한다
                if (e is PageProgress { Index: >= 3, Done: 2 } && !cancel.IsCancellationRequested)
                {
                    cancel.Cancel();
                    openedAtCancel = reader.Opened;
                }
            },
            cancel.Token);

        Assert.True(results.Count(r => r.Status == ItemStatus.Canceled) >= 40);
        Assert.InRange(reader.Opened, openedAtCancel, openedAtCancel + 2);
        // 끝까지 처리한 파일의 결과만 남는다. 임시 파일도 없다.
        var succeeded = results.Where(r => r.Status == ItemStatus.Succeeded).SelectMany(r => r.Outputs).Select(Path.GetFileName);
        Assert.Equal(succeeded.Order(StringComparer.Ordinal), OutputNames());
        Assert.Equal(finished, results.Count(r => r.Status == ItemStatus.Succeeded));
    }

    [Fact]
    public async Task 중간에_실패한_파일은_앞쪽_결과도_남기지_않는다()
    {
        var result = Assert.Single(await Run(
            Options() with { Readers = [new FakeReader(pages: 5, failAt: 4)] }, Path.Combine(Root, "a.fake")));

        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Equal("4쪽 실패", result.Message);
        Assert.Empty(result.Outputs);
        Assert.Empty(OutputNames());
    }

    [Fact]
    public async Task 여러_단계를_거쳐도_저장은_한_번만_한다()
    {
        var encoder = new CountingEncoder();
        var step = new InvertStep();
        var input = SaveColor("a.png", new(10, 20, 30));

        var output = await RunOne(Options() with { Encoder = encoder, Steps = [step, step, step] }, input);

        Assert.Equal(1, encoder.Count);
        Assert.Equal(3, step.Count);
        using var image = SKBitmap.Decode(output);
        // 중간에 JPG로 저장했다면 값이 정확히 같을 수 없다
        Assert.Equal(new SKColor(245, 235, 225), image.GetPixel(4, 4));
        Assert.Single(OutputNames());
    }

    private sealed class FakeReader(int pages, int failAt = 0) : ISourceReader
    {
        private int _opened;
        public int Opened => _opened;
        public bool CanRead(string path) => true;

        public IImageSource Open(string path, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _opened);
            return new Source(pages, failAt);
        }

        private sealed class Source(int pages, int failAt) : IImageSource
        {
            public IReadOnlyList<int> Pages { get; } = [.. Enumerable.Range(1, pages)];
            public int PageCount => pages;
            public string? Note => null;
            public SKBitmap Load(int page) => page == failAt ? throw new JobException($"{page}쪽 실패") : Solid(SKColors.Blue);
            public void Dispose() { }
        }
    }

    private sealed class CountingEncoder : IImageEncoder
    {
        private readonly ImageEncoder _inner = new(new(ImageFormat.Png));
        public int Count { get; private set; }
        public string Extension => _inner.Extension;

        public void Encode(SKBitmap image, Stream output)
        {
            Count++;
            _inner.Encode(image, output);
        }
    }
}

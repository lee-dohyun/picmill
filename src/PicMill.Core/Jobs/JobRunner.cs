using PicMill.Core.Output;
using SkiaSharp;

namespace PicMill.Core.Jobs;

/// <summary>
/// 파일을 하나씩 읽고, 바꾸고, 저장한다. 한 파일이 실패해도 나머지는 계속한다.
/// 파일 하나의 결과는 전부 남거나 전부 남지 않는다. 쪽이 여럿인 파일이 중간에 실패하거나 취소되면 앞쪽 결과도 지운다.
/// </summary>
public static class JobRunner
{
    /// <summary>결과는 <paramref name="items"/>와 같은 순서다. 취소해도 예외를 던지지 않고, 끝내지 못한 파일을 Canceled로 돌려준다.</summary>
    /// <param name="report">작업 스레드에서 여러 번, 동시에 부른다.</param>
    public static async Task<IReadOnlyList<ItemResult>> RunAsync(
        IReadOnlyList<JobItem> items, JobOptions options, Action<JobEvent>? report = null, CancellationToken cancellation = default)
    {
        var results = new ItemResult[items.Count];
        var writer = new OutputWriter(options.Output, options.Encoder, items.Count);
        var next = -1;

        void Work()
        {
            int index;
            while ((index = Interlocked.Increment(ref next)) < items.Count)
            {
                results[index] = Process(items[index], index, options, writer, report, cancellation);
                report?.Invoke(new ItemFinished(index, results[index]));
            }
        }

        // 해독과 저장이 오래 걸리는 동기 작업이라 공용 스레드를 막지 않게 따로 만든다
        var workers = Enumerable.Range(0, Math.Clamp(options.Parallelism, 1, Math.Max(1, items.Count)))
            .Select(_ => Task.Factory.StartNew(Work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        await Task.WhenAll(workers).ConfigureAwait(false);
        return results;
    }

    private static ItemResult Process(
        JobItem item, int index, JobOptions options, OutputWriter writer, Action<JobEvent>? report, CancellationToken cancellation)
    {
        var outputs = new List<string>();
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var reader = options.Readers.FirstOrDefault(r => r.CanRead(item.Path))
                ?? throw new JobException("지원하지 않는 파일 형식입니다.");
            using var source = reader.Open(item.Path, cancellation);
            report?.Invoke(new PageProgress(index, 0, source.Pages.Count));

            var skipped = 0;
            for (var i = 0; i < source.Pages.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var page = source.Pages[i];
                var target = writer.Plan(item, index, page, source.PageCount);
                if (target is null)
                {
                    skipped++;
                }
                else
                {
                    using var image = Transform(source.Load(page), options.Steps, cancellation);
                    outputs.Add(writer.Write(target, image, cancellation));
                }
                report?.Invoke(new PageProgress(index, i + 1, source.Pages.Count));
            }

            if (outputs.Count == 0) return new(item, ItemStatus.Skipped, outputs, "같은 이름의 파일이 이미 있습니다.");
            var notes = new[] { source.Note, skipped > 0 ? $"{skipped}쪽은 같은 이름의 파일이 있어 건너뛰었습니다." : null };
            var note = string.Join(" ", notes.Where(n => n is not null));
            return new(item, ItemStatus.Succeeded, outputs, note.Length == 0 ? null : note);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return new(item, ItemStatus.Canceled, [], Discard(outputs));
        }
        catch (Exception e)
        {
            var leftover = Discard(outputs);
            var reason = FailureReason.Describe(e);
            return new(item, ItemStatus.Failed, [], leftover is null ? reason : $"{reason} {leftover}");
        }
    }

    private static SKBitmap Transform(SKBitmap image, IReadOnlyList<IImageStep> steps, CancellationToken cancellation)
    {
        try
        {
            foreach (var step in steps)
            {
                cancellation.ThrowIfCancellationRequested();
                var changed = step.Apply(image);
                if (ReferenceEquals(changed, image)) continue;
                image.Dispose();
                image = changed;
            }
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    /// <summary>이 작업에서 만든 파일만 지운다. 지우지 못한 파일이 있으면 안내를 돌려준다.</summary>
    private static string? Discard(List<string> outputs)
    {
        var left = 0;
        foreach (var path in outputs)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                left++;
            }
        }
        return left == 0 ? null : $"먼저 만든 파일 {left}개를 지우지 못했습니다.";
    }
}

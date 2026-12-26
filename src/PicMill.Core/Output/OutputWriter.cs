using PicMill.Core.Jobs;
using SkiaSharp;

namespace PicMill.Core.Output;

/// <summary>저장할 이름을 정하고, 다 만든 파일만 그 이름으로 옮긴다. 이미 있는 파일은 절대 덮어쓰지 않는다.</summary>
internal sealed class OutputWriter(OutputOptions options, IImageEncoder encoder, int itemCount)
{
    /// <summary>이번 작업에서 이미 쓰기로 한 경로. 운영체제에 상관없이 대소문자만 다른 이름은 같은 것으로 본다.</summary>
    private readonly HashSet<string> _claimed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    /// <summary>저장할 경로를 정한다. 건너뛰어야 하면 null.</summary>
    public string? Plan(JobItem item, int index, int page, int pageCount)
    {
        var directory = options.Directory ?? Path.GetDirectoryName(Path.GetFullPath(item.Path))!;
        if (options.Directory is not null && options.KeepFolders && item.Folder.Length > 0)
        {
            directory = Path.Combine(directory, item.Folder);
        }
        var name = NameTemplate.Format(
            options.NameTemplate, Path.GetFileNameWithoutExtension(item.Path), page, pageCount, index + 1, itemCount);
        var path = Path.GetFullPath(Path.Combine(directory, name + encoder.Extension));

        lock (_lock)
        {
            // 이번 작업의 다른 파일이 먼저 쓴 이름이면 건너뛰지 않는다. 건너뛰면 결과 하나가 조용히 사라진다.
            if (options.ExistingFile == ExistingFile.Skip && !_claimed.Contains(path) && Exists(path)) return null;
            return ClaimFree(path);
        }
    }

    public string Write(string path, SKBitmap image, CancellationToken cancellation)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".picmill-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16))
            {
                encoder.Encode(image, stream);
            }
            cancellation.ThrowIfCancellationRequested();
            while (true)
            {
                try
                {
                    File.Move(temporary, path, overwrite: false);
                    return path;
                }
                catch (IOException) when (File.Exists(temporary) && Exists(path))
                {
                    // 이름을 정한 뒤에 다른 프로그램이 같은 이름을 만들었다
                    lock (_lock) path = ClaimFree(path);
                }
            }
        }
        finally
        {
            // 옮긴 뒤에는 없으므로 아무 일도 하지 않는다
            try
            {
                File.Delete(temporary);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private string ClaimFree(string path)
    {
        var stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
        var candidate = path;
        for (var n = 2; Exists(candidate) || !_claimed.Add(candidate); n++) candidate = $"{stem} ({n}){encoder.Extension}";
        return candidate;
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
}

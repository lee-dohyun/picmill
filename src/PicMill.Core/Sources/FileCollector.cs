using System.Globalization;
using PicMill.Core.Jobs;

namespace PicMill.Core.Sources;

/// <param name="Unsupported">형식을 지원하지 않아 뺀 파일 수.</param>
/// <param name="Unreadable">권한이 없는 등의 이유로 열지 못한 폴더 수.</param>
public sealed record CollectedFiles(IReadOnlyList<JobItem> Items, int Unsupported, int Unreadable);

/// <summary>사용자가 넣은 파일과 폴더에서 처리할 파일을 찾는다.</summary>
public static class FileCollector
{
    // "사진 2"가 "사진 10"보다 앞에 오게 한다. 순번을 붙일 때 이 순서를 쓴다.
    private static readonly StringComparer NaturalOrder =
        StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.NumericOrdering | CompareOptions.IgnoreCase);

    public static StringComparer PathComparer { get; } =
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    public static CollectedFiles Collect(
        IEnumerable<string> paths, IReadOnlyList<ISourceReader> readers, CancellationToken cancellation = default)
    {
        var items = new List<JobItem>();
        var seen = new HashSet<string>(PathComparer);
        var unsupported = 0;
        var unreadable = 0;

        void AddFile(string path, string folder)
        {
            if (!readers.Any(r => r.CanRead(path))) unsupported++;
            else if (seen.Add(path)) items.Add(new(path, folder));
        }

        void AddDirectory(DirectoryInfo directory, string folder)
        {
            cancellation.ThrowIfCancellationRequested();
            FileSystemInfo[] entries;
            try
            {
                entries = directory.GetFileSystemInfos("*", new EnumerationOptions
                {
                    AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                    IgnoreInaccessible = false,
                });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                unreadable++;
                return;
            }

            foreach (var file in entries.OfType<FileInfo>().OrderBy(f => f.Name, NaturalOrder)) AddFile(file.FullName, folder);
            foreach (var child in entries.OfType<DirectoryInfo>().OrderBy(d => d.Name, NaturalOrder))
            {
                // 링크를 따라가면 끝없이 돌 수 있다. OneDrive 폴더는 링크가 아니므로 그대로 들어간다.
                if (child.LinkTarget is null) AddDirectory(child, Path.Combine(folder, child.Name));
            }
        }

        foreach (var path in paths.Select(Path.GetFullPath).OrderBy(p => p, NaturalOrder))
        {
            if (Directory.Exists(path))
            {
                var directory = new DirectoryInfo(path);
                // 드라이브 전체(C:\)를 넣으면 이름에 폴더로 쓸 수 없는 글자가 있다
                AddDirectory(directory, directory.Parent is null ? "" : directory.Name);
            }
            else
            {
                AddFile(path, "");
            }
        }
        return new(items, unsupported, unreadable);
    }
}

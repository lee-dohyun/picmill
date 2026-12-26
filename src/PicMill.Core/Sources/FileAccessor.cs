namespace PicMill.Core.Sources;

internal static class FileAccessor
{
    /// <summary>읽기 전용으로 연다. 다른 프로그램에서 열어 둔 파일도 읽을 수 있게 한다.</summary>
    public static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public static byte[] ReadAll(string path)
    {
        using var stream = Open(path);
        var bytes = GC.AllocateUninitializedArray<byte>(checked((int)stream.Length));
        stream.ReadExactly(bytes);
        return bytes;
    }
}

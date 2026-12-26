namespace PicMill.Core.Jobs;

internal static class FailureReason
{
    private const int WindowsSharingViolation = unchecked((int)0x80070020);
    private const int WindowsDiskFull = unchecked((int)0x80070070);
    private const int WindowsHandleDiskFull = unchecked((int)0x80070027);
    private const int LinuxNoSpace = 28;

    public static string Describe(Exception e) => e switch
    {
        JobException => e.Message,
        FileNotFoundException or DirectoryNotFoundException => "파일이나 폴더를 찾을 수 없습니다.",
        UnauthorizedAccessException => "파일을 읽거나 저장할 권한이 없습니다.",
        PathTooLongException => "저장할 경로가 너무 깁니다.",
        IOException { HResult: WindowsSharingViolation } => "다른 프로그램이 파일을 쓰고 있습니다.",
        IOException { HResult: WindowsDiskFull or WindowsHandleDiskFull or LinuxNoSpace } => "디스크에 남은 공간이 없습니다.",
        OutOfMemoryException => "이미지가 너무 커서 메모리가 부족합니다.",
        _ => $"처리하지 못했습니다. ({e.Message})",
    };
}

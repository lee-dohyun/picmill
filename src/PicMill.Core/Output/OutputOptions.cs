namespace PicMill.Core.Output;

public enum ExistingFile
{
    /// <summary>이름 뒤에 (2), (3)을 붙여 새로 저장한다.</summary>
    AddNumber,
    /// <summary>저장하지 않고 넘어간다.</summary>
    Skip,
}

/// <summary>결과를 어디에 어떤 이름으로 저장할지 정한다. 이미 있는 파일을 덮어쓰는 선택은 없다.</summary>
public sealed record OutputOptions
{
    /// <summary>저장할 폴더. null이면 원본이 있는 폴더에 저장한다.</summary>
    public string? Directory { get; init; }

    /// <summary>폴더째 넣은 파일의 하위 폴더를 저장할 폴더 안에 그대로 만든다.</summary>
    public bool KeepFolders { get; init; } = true;

    public string NameTemplate { get; init; } = Output.NameTemplate.Default;

    public ExistingFile ExistingFile { get; init; } = ExistingFile.AddNumber;
}

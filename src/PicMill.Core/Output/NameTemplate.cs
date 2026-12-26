using System.Globalization;
using System.Text;

namespace PicMill.Core.Output;

/// <summary>
/// 파일 이름 규칙. {name}은 원래 이름, {page}는 쪽 번호, {number}는 목록에서의 순번이다.
/// 번호는 이름순으로 정렬해도 순서가 맞게 앞에 0을 채운다.
/// </summary>
public static class NameTemplate
{
    public const string Name = "{name}";
    public const string Page = "{page}";
    public const string Number = "{number}";
    public const string Default = Name;

    // 파일 이름 한계는 255자다. "_123", " (2)", 확장자가 붙을 자리를 남긴다.
    private const int MaxLength = 200;

    // 어느 운영체제에서 만들어도 Windows에서 열 수 있게 Windows 규칙을 항상 적용한다
    private static readonly char[] Invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> Reserved = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(n => new[] { $"COM{n}", $"LPT{n}" })],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>확장자를 뺀 파일 이름을 만든다. 쪽이 여럿인데 {page}가 없으면 끝에 쪽 번호를 붙인다.</summary>
    public static string Format(string template, string name, int page, int pageCount, int number, int count)
    {
        var suffix = "";
        var pageText = Pad(page, pageCount);
        if (pageCount > 1 && !template.Contains(Page, StringComparison.OrdinalIgnoreCase)) suffix = "_" + pageText;

        // 원래 이름에 "{page}" 같은 글자가 있어도 다시 바뀌지 않게 한 번에 훑는다
        var values = new[] { (Name, name), (Page, pageText), (Number, Pad(number, count)) };
        var result = new StringBuilder();
        for (var i = 0; i < template.Length;)
        {
            var (token, value) = values.FirstOrDefault(v => Match(template, i, v.Item1), (template[i..(i + 1)], template[i..(i + 1)]));
            result.Append(value);
            i += token.Length;
        }
        return Clean(result.ToString(), suffix);
    }

    private static bool Match(string template, int index, string token) =>
        string.Compare(template, index, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) == 0;

    private static string Pad(int value, int max) =>
        value.ToString(CultureInfo.InvariantCulture).PadLeft(max.ToString(CultureInfo.InvariantCulture).Length, '0');

    private static string Clean(string value, string suffix)
    {
        var text = string.Concat(value.Select(c => char.IsControl(c) || Invalid.Contains(c) ? '_' : c)).Trim();
        if (text.Length > MaxLength)
        {
            // 이모지처럼 두 칸을 쓰는 글자의 가운데를 자르지 않는다
            text = text[..(char.IsHighSurrogate(text[MaxLength - 1]) ? MaxLength - 1 : MaxLength)];
        }
        text = text.TrimEnd('.', ' ');
        if (text.Length == 0) text = "image";
        // Windows는 확장자를 붙여도 CON.txt 같은 이름을 만들지 못한다
        if (Reserved.Contains(text.Split('.')[0].TrimEnd())) text = "_" + text;
        return text + suffix;
    }
}

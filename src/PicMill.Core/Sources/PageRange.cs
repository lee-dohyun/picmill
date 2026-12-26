using System.Globalization;

namespace PicMill.Core.Sources;

/// <summary>변환할 쪽. "1-3, 5, 8-"처럼 적고, 비어 있으면 모든 쪽이다. 물결표(~)도 쓸 수 있다.</summary>
public sealed class PageRange
{
    private readonly IReadOnlyList<(int First, int Last)> _parts;

    private PageRange(IReadOnlyList<(int, int)> parts) => _parts = parts;

    public static PageRange All { get; } = new([]);

    public static bool TryParse(string? text, out PageRange range)
    {
        range = All;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var parts = new List<(int, int)>();
        foreach (var part in text.Split(','))
        {
            var ends = part.Split('-', '~', '–', '～');
            if (ends.Length > 2 || !ends.All(e => string.IsNullOrWhiteSpace(e) || Number(e) > 0)) return false;
            var first = string.IsNullOrWhiteSpace(ends[0]) ? 0 : Number(ends[0]);
            if (ends.Length == 1)
            {
                if (first == 0) return false;
                parts.Add((first, first));
                continue;
            }
            var last = string.IsNullOrWhiteSpace(ends[1]) ? int.MaxValue : Number(ends[1]);
            if ((first == 0 && last == int.MaxValue) || last < first) return false;
            parts.Add((Math.Max(first, 1), last));
        }
        range = new(parts);
        return true;
    }

    /// <summary>실제로 있는 쪽만 앞에서부터 한 번씩 돌려준다.</summary>
    public IReadOnlyList<int> Select(int pageCount) =>
        [.. Enumerable.Range(1, pageCount).Where(p => _parts.Count == 0 || _parts.Any(r => p >= r.First && p <= r.Last))];

    private static int Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
}

using System.Reflection;
using System.Text.Unicode;

namespace Lucene.Support;

public class UnicodeBlock
{
    private static readonly (int Start, int End, UnicodeRange Range)[] Ranges = BuildRanges();

    private static (int Start, int End, UnicodeRange Range)[] BuildRanges()
    {
        var list = new List<(int Start, int End, UnicodeRange Range)>();
        foreach (var prop in typeof(UnicodeRanges).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (prop.PropertyType != typeof(UnicodeRange) || prop.Name is "All" or "None")
                continue;
            var range = (UnicodeRange?)prop.GetValue(null);
            if (range is not null && range.Length > 0)
                list.Add((range.FirstCodePoint, range.FirstCodePoint + range.Length - 1, range));
        }
        list.Sort((a, b) => a.Start.CompareTo(b.Start));
        return list.ToArray();
    }

    public static UnicodeRange? Of(char c)
    {
        int cp = c;
        int lo = 0, hi = Ranges.Length - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            var r = Ranges[mid];
            if (cp < r.Start)
                hi = mid - 1;
            else if (cp > r.End)
                lo = mid + 1;
            else
                return r.Range;
        }
        return null;
    }
}

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Lucene.Support;

public class Matcher
{
    private static readonly ConditionalWeakTable<Regex, Regex> AnchoredCache = new();
    private static readonly ConditionalWeakTable<Regex, int[]> GroupMapCache = new();

    private readonly Regex regex;
    private string val;
    private StringBuilder? sbSource;
    private ICharSequence? csSource;
    private Match? currentMatch;
    private int searchStart;
    private int appendPos;
    private bool exhausted;

    public Matcher(Regex regex, string val)
    {
        this.regex = regex;
        this.val = val;
    }

    public Matcher(Regex regex, StringBuilder source)
    {
        this.regex = regex;
        sbSource = source;
        val = source.ToString();
    }

    public Matcher(Regex regex, ICharSequence source)
    {
        this.regex = regex;
        csSource = source;
        val = source.ToString();
    }

    private int[] GroupMap => GroupMapCache.GetValue(regex, BuildGroupMap);

    private int MapGroup(int group)
    {
        int[] map = GroupMap;
        return map.Length == 0 ? group : map[group];
    }

    private static Regex BuildAnchored(Regex regex)
    {
        string pattern = (regex.Options & RegexOptions.IgnorePatternWhitespace) != 0
            ? $"\\A(?:{regex}\n)\\z"
            : $"\\A(?:{regex})\\z";
        return new Regex(pattern, regex.Options, regex.MatchTimeout);
    }

    private static int[] BuildGroupMap(Regex regex)
    {
        string pattern = regex.ToString();
        bool ignoreWs = (regex.Options & RegexOptions.IgnorePatternWhitespace) != 0;
        bool explicitCapture = (regex.Options & RegexOptions.ExplicitCapture) != 0;
        var entries = new List<int>();
        bool sawNamed = false;
        bool sawNamedBeforeUnnamed = false;
        bool inCharClass = false;
        int nextUnnamed = 1;

        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];
            if (c == '\\')
            {
                i++;
                continue;
            }
            if (inCharClass)
            {
                if (c == ']')
                    inCharClass = false;
                continue;
            }
            if (c == '[')
            {
                inCharClass = true;
                if (i + 1 < pattern.Length && pattern[i + 1] == '^')
                    i++;
                if (i + 1 < pattern.Length && pattern[i + 1] == ']')
                    i++;
                continue;
            }
            if (ignoreWs && c == '#')
            {
                while (i < pattern.Length && pattern[i] != '\n')
                    i++;
                continue;
            }
            if (c != '(')
                continue;

            if (i + 1 < pattern.Length && pattern[i + 1] == '?')
            {
                if (i + 2 < pattern.Length && pattern[i + 2] == '#')
                {
                    while (i < pattern.Length && pattern[i] != ')')
                        i++;
                    continue;
                }
                if (i + 3 < pattern.Length && pattern[i + 2] == '<' && pattern[i + 3] is not ('=' or '!'))
                {
                    int end = pattern.IndexOf('>', i + 3);
                    if (end > i + 3)
                    {
                        string name = pattern.Substring(i + 3, end - (i + 3));
                        if (!name.Contains('-', StringComparison.Ordinal))
                        {
                            sawNamed = true;
                            entries.Add(regex.GroupNumberFromName(name));
                        }
                        i = end;
                    }
                    continue;
                }
                if (i + 3 < pattern.Length && pattern[i + 2] == '\'')
                {
                    int end = pattern.IndexOf('\'', i + 3);
                    if (end > i + 3)
                    {
                        string name = pattern.Substring(i + 3, end - (i + 3));
                        if (!name.Contains('-', StringComparison.Ordinal))
                        {
                            sawNamed = true;
                            entries.Add(regex.GroupNumberFromName(name));
                        }
                        i = end;
                    }
                    continue;
                }
                continue;
            }

            if (!explicitCapture)
            {
                if (sawNamed)
                    sawNamedBeforeUnnamed = true;
                entries.Add(-1);
            }
        }

        if (!sawNamedBeforeUnnamed)
            return [];

        var map = new int[entries.Count + 1];
        for (int i = 0; i < entries.Count; i++)
            map[i + 1] = entries[i] >= 0 ? entries[i] : nextUnnamed++;
        return map;
    }

    private void RequireMatch()
    {
        if (currentMatch is null)
            throw new InvalidOperationException("No match found");
    }

    private void RefreshSource()
    {
        if (sbSource is not null)
            val = sbSource.ToString();
        else if (csSource is not null)
            val = csSource.ToString();
    }

    public void AppendReplacement(StringBuilder output, string replacement)
    {
        RequireMatch();
        ArgumentNullException.ThrowIfNull(replacement);
        var buf = new StringBuilder();
        buf.Append(val, appendPos, currentMatch!.Index - appendPos);
        int groupCount = GroupCount;
        int cursor = 0;
        while (cursor < replacement.Length)
        {
            char nextChar = replacement[cursor];
            if (nextChar == '\\')
            {
                cursor++;
                if (cursor == replacement.Length)
                    throw new ArgumentException("character to be escaped is missing");
                buf.Append(replacement[cursor++]);
            }
            else if (nextChar == '$')
            {
                cursor++;
                if (cursor == replacement.Length)
                    throw new ArgumentException("Illegal group reference: group index is missing");
                nextChar = replacement[cursor];
                int refNum;
                bool namedRef = false;
                if (nextChar == '{')
                {
                    namedRef = true;
                    cursor++;
                    int nameStart = cursor;
                    while (cursor < replacement.Length && replacement[cursor] != '}')
                        cursor++;
                    if (cursor == replacement.Length || cursor == nameStart)
                        throw new ArgumentException("named capturing group is missing trailing '}'");
                    string gname = replacement.Substring(nameStart, cursor - nameStart);
                    cursor++;
                    refNum = regex.GroupNumberFromName(gname);
                    if (refNum < 0)
                        throw new ArgumentException($"No group with name {{{gname}}}");
                }
                else
                {
                    refNum = nextChar - '0';
                    if (refNum < 0 || refNum > 9)
                        throw new ArgumentException("Illegal group reference");
                    cursor++;
                    while (cursor < replacement.Length)
                    {
                        int digit = replacement[cursor] - '0';
                        if (digit < 0 || digit > 9)
                            break;
                        int candidate = refNum * 10 + digit;
                        if (candidate > groupCount)
                            break;
                        refNum = candidate;
                        cursor++;
                    }
                    if (refNum > groupCount)
                        throw new IndexOutOfRangeException($"No group {refNum}");
                }
                var group = refNum == 0 ? currentMatch.Groups[0] : namedRef ? currentMatch.Groups[refNum] : currentMatch.Groups[MapGroup(refNum)];
                if (group.Success)
                    buf.Append(group.Value);
            }
            else
            {
                buf.Append(nextChar);
                cursor++;
            }
        }
        output.Append(buf.ToString());
        appendPos = currentMatch.Index + currentMatch.Length;
    }

    public void AppendTail(StringBuilder output)
    {
        output.Append(val.Substring(appendPos));
        appendPos = val.Length;
    }

    public int GetEnd(int group)
    {
        RequireMatch();
        if (group < 0 || group > GroupCount)
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[MapGroup(group)];
        return g.Success ? g.Index + g.Length : -1;
    }

    public int End
    {
        get
        {
            RequireMatch();
            return currentMatch!.Index + currentMatch.Length;
        }
    }

    public bool Find()
    {
        if (exhausted || searchStart > val.Length)
        {
            currentMatch = null;
            exhausted = true;
            return false;
        }
        var match = regex.Match(val, searchStart);
        if (!match.Success)
        {
            currentMatch = null;
            exhausted = true;
            return false;
        }
        currentMatch = match;
        searchStart = match.Length == 0 ? match.Index + 1 : match.Index + match.Length;
        return true;
    }

    public string? Group(int group)
    {
        RequireMatch();
        if (group < 0 || group > GroupCount)
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[MapGroup(group)];
        return g.Success ? g.Value : null;
    }

    public string Group()
    {
        RequireMatch();
        return currentMatch!.Value;
    }

    public int GroupCount
    {
        get
        {
            int[] map = GroupMap;
            return map.Length > 0 ? map.Length - 1 : regex.GetGroupNumbers().Length - 1;
        }
    }

    public bool Matches()
    {
        var anchored = AnchoredCache.GetValue(regex, BuildAnchored);
        var match = anchored.Match(val);
        if (match.Success)
        {
            currentMatch = match;
            searchStart = match.Length == 0 ? 1 : match.Length;
            exhausted = false;
            return true;
        }
        currentMatch = null;
        exhausted = true;
        return false;
    }

    public string ReplaceAll(string replacement)
    {
        Reset();
        var sb = new StringBuilder();
        while (Find())
            AppendReplacement(sb, replacement);
        AppendTail(sb);
        return sb.ToString();
    }

    public string ReplaceFirst(string replacement)
    {
        Reset();
        var sb = new StringBuilder();
        if (Find())
            AppendReplacement(sb, replacement);
        AppendTail(sb);
        return sb.ToString();
    }

    public void Reset(string input)
    {
        sbSource = null;
        csSource = null;
        val = input;
        Reset();
    }

    public void Reset(ICharSequence input)
    {
        sbSource = null;
        csSource = input;
        Reset();
    }

    public void Reset()
    {
        RefreshSource();
        currentMatch = null;
        searchStart = 0;
        appendPos = 0;
        exhausted = false;
    }

    public void Reset(StringBuilder input)
    {
        csSource = null;
        sbSource = input;
        Reset();
    }

    public int GetStart(int group)
    {
        RequireMatch();
        if (group < 0 || group > GroupCount)
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[MapGroup(group)];
        return g.Success ? g.Index : -1;
    }

    public int Start
    {
        get
        {
            RequireMatch();
            return currentMatch!.Index;
        }
    }
}

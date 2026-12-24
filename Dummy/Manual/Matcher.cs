using J2N.Text;
using System.Text;
using System.Text.RegularExpressions;

namespace J2N;

public class Matcher<T1>
{
    private Func<T1, bool> value;

    public Matcher(Func<T1, bool> value)
    {
        this.value = value;
    }

    public bool Matches(T1 val)
    {
        return value(val);
    }

    public Matcher<T1> Or(Matcher<T1> other)
    {
        return new Matcher<T1>(v => value(v) || other.value(v));
    }
}

public class Matcher
{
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
        int groupCount = GroupCount();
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
                if (nextChar == '{')
                {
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
                var group = currentMatch.Groups[refNum];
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

    public int End(int group)
    {
        RequireMatch();
        if (group < 0 || group > GroupCount())
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[group];
        return g.Success ? g.Index + g.Length : -1;
    }

    public int End()
    {
        RequireMatch();
        return currentMatch!.Index + currentMatch.Length;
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
        if (group < 0 || group > GroupCount())
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[group];
        return g.Success ? g.Value : null;
    }

    public string Group()
    {
        RequireMatch();
        return currentMatch!.Value;
    }

    public int GroupCount()
    {
        return regex.GetGroupNumbers().Length - 1;
    }

    public bool Matches()
    {
        var match = regex.Match(val, 0);
        if (match.Success && match.Index == 0 && match.Length == val.Length)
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

    public int Start(int group)
    {
        RequireMatch();
        if (group < 0 || group > GroupCount())
            throw new IndexOutOfRangeException($"No group {group}");
        var g = currentMatch!.Groups[group];
        return g.Success ? g.Index : -1;
    }

    public int Start()
    {
        RequireMatch();
        return currentMatch!.Index;
    }
}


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
    private Regex regex;
    private MatchCollection matches;
    private string val;

    public Matcher(Regex regex, string val)
    {
        this.regex = regex;
        this.val = val;
    }

    public void AppendReplacement(StringBuffer cumulativeOutput, string replacement)
    {
        throw new NotImplementedException();
    }

    public void AppendTail(StringBuffer cumulativeOutput)
    {
        throw new NotImplementedException();
    }

    public int End(int v)
    {
        throw new NotImplementedException();
    }

    public int End()
    {
        return matches[0].Index + matches[0].Length;
    }

    public bool Find()
    {
        var end = matches is null ? 0 : End();
        this.matches = regex.Matches(val, end);
        return matches.Count > 0;
    }

    public string? Group(int v)
    {
        var group = matches[0].Groups[v];
        return group.Success ? group.Value : null;
    }

    public string Group()
    {
        return matches[0].Value;
    }

    public int GroupCount()
    {
        throw new NotImplementedException();
    }

    public bool Matches()
    {
        var match = regex.Match(val, 0);
        if (!match.Success)
            return false;
        if (match.Index != 0)
            return false;
        if (match.Length != val.Length)
            return false;
        return true;
    }
    public string ReplaceAll(string v)
    {
        throw new NotImplementedException();
    }

    public string ReplaceFirst(string replacement)
    {
        throw new NotImplementedException();
    }

    public void Reset(string fileName)
    {
        val = fileName;
    }
    public void Reset(ICharSequence fileName)
    {
        val = fileName.ToString();
    }


    public void Reset()
    {
        throw new NotImplementedException();
    }

    public void Reset(StringBuilder str)
    {
        val = str.ToString();
    }

    public int Start(int v)
    {
        throw new NotImplementedException();
    }

    public int Start()
    {
        return matches[0].Index;
    }
}
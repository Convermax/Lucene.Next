
using System.Text.RegularExpressions;

namespace System;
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

    public bool Find()
    {
        this.matches = regex.Matches(val);
        return matches.Count > 0;
    }

    public string Group(int v)
    {
        return matches[v].Value;
    }

    public string Group()
    {
        throw new NotImplementedException();
    }

    public bool Matches()
    {
        return regex.IsMatch(val);
    }
    public string ReplaceAll(string v)
    {
        throw new NotImplementedException();
    }

    public void Reset(string fileName)
    {
        val = fileName;
    }
}
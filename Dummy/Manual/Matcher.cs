
using J2N.Text;
using System.Text;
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
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public int Start(int v)
    {
        throw new NotImplementedException();
    }

    public int Start()
    {
        throw new NotImplementedException();
    }
}
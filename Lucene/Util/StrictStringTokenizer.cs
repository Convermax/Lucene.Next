namespace Lucene.Util;

/// <summary>
/// Used for parsing Version strings so we don't have to use overkill String.split nor
/// StringTokenizer (which silently skips empty tokens).
/// </summary>
internal sealed class StrictStringTokenizer
{
    public StrictStringTokenizer(string s, char delimiter)
    {
        this.s = s;
        this.delimiter = delimiter;
    }

    public string NextToken()
    {
        if (pos < 0)
        {
            throw new InvalidOperationException("no more tokens");
        }

        int pos1 = s.IndexOf(delimiter, pos);
        string s1;
        if (pos1 >= 0)
        {
            s1 = s.SubstringFromTo(pos, pos1);
            pos = pos1 + 1;
        }
        else
        {
            s1 = s.Substring(pos);
            pos = -1;
        }

        return s1;
    }

    public bool HasMoreTokens()
    {
        return pos >= 0;
    }

    private readonly string s;
    private readonly char delimiter;
    private int pos;
}

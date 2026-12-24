using System.Text;

namespace Lucene.Analysis.Compound.Hyphenation;

public class Hyphen
{
    public string preBreak;
    public string noBreak;
    public string postBreak;
    internal Hyphen(string pre, string no, string post)
    {
        preBreak = pre;
        noBreak = no;
        postBreak = post;
    }

    internal Hyphen(string pre)
    {
        preBreak = pre;
        noBreak = null;
        postBreak = null;
    }

    public override string ToString()
    {
        if (noBreak == null && postBreak == null && preBreak != null && preBreak.Equals("-"))
        {
            return "-";
        }

        StringBuilder res = new StringBuilder("{");
        res.Append(preBreak);
        res.Append("}{");
        res.Append(postBreak);
        res.Append("}{");
        res.Append(noBreak);
        res.Append('}');
        return res.ToString();
    }
}

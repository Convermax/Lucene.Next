using Lucene.Util;

namespace Lucene.Misc;

/// <summary>
/// Holder for a term along with its statistics (<c>DocFreq</c> and <c>TotalTermFreq</c>).
/// </summary>
public sealed class TermStats
{
    public BytesRef Termtext;
    public string Field;
    public int DocFreq;
    public long TotalTermFreq;
    internal TermStats(string field, BytesRef termtext, int df, long tf)
    {
        this.Termtext = BytesRef.DeepCopyOf(termtext);
        this.Field = field;
        this.DocFreq = df;
        this.TotalTermFreq = tf;
    }

    internal string TermText => Termtext.Utf8ToString();

    public override string ToString()
    {
        return ("TermStats: term=" + Termtext.Utf8ToString() + " docFreq=" + DocFreq + " totalTermFreq=" + TotalTermFreq);
    }
}

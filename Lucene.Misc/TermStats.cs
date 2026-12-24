using Lucene.Util;

namespace Lucene.Misc;

/// <summary>
/// Holder for a term along with its statistics (<c>DocFreq</c> and <c>TotalTermFreq</c>).
/// </summary>
public sealed class TermStats
{
    public BytesRef termtext;
    public string field;
    public int docFreq;
    public long totalTermFreq;
    internal TermStats(string field, BytesRef termtext, int df, long tf)
    {
        this.termtext = BytesRef.DeepCopyOf(termtext);
        this.field = field;
        this.docFreq = df;
        this.totalTermFreq = tf;
    }

    internal string GetTermText()
    {
        return termtext.Utf8ToString();
    }

    public override string ToString()
    {
        return ("TermStats: term=" + termtext.Utf8ToString() + " docFreq=" + docFreq + " totalTermFreq=" + totalTermFreq);
    }
}

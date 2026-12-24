using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Te;

/// <summary>
/// Stemmer for Telugu.
/// </summary>
/// <remarks>Since: 9.0.0</remarks>
internal class TeluguStemmer
{
    internal virtual int Stem(char[] buffer, int len)
    {
        // 4
        if ((len > 5) && (EndsWith(buffer, len, "ళ్ళు") || EndsWith(buffer, len, "డ్లు")))
            return len - 4;
        // 2
        if ((len > 3) && (EndsWith(buffer, len, "డు") || EndsWith(buffer, len, "ము") || EndsWith(buffer, len, "వు") || EndsWith(buffer, len, "లు") || EndsWith(buffer, len, "ని") || EndsWith(buffer, len, "ను") || EndsWith(buffer, len, "చే") || EndsWith(buffer, len, "కై") || EndsWith(buffer, len, "లో") || EndsWith(buffer, len, "డు") || EndsWith(buffer, len, "ది") || EndsWith(buffer, len, "కి") || EndsWith(buffer, len, "సు") || EndsWith(buffer, len, "వై") || EndsWith(buffer, len, "పై")))
            return len - 2;
        // 1
        if ((len > 2) && (EndsWith(buffer, len, "ి") || EndsWith(buffer, len, "ీ") || EndsWith(buffer, len, "ు") || EndsWith(buffer, len, "ూ") || EndsWith(buffer, len, "ె") || EndsWith(buffer, len, "ే") || EndsWith(buffer, len, "ొ") || EndsWith(buffer, len, "ో") || EndsWith(buffer, len, "ా")))
            return len - 1;
        return len;
    }
}

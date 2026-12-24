using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Bn;

/// <summary>
/// <para>
/// Stemmer for Bengali.
/// </para>
/// <para>
/// The algorithm is based on the report in: <i>Natural Language Processing in an Indian Language
/// (Bengali)-I: Verb Phrase Analysis</i> P Sengupta and B B Chaudhuri
/// </para>
/// <para>
/// Few Stemmer criteria are taken from:
/// <i>http://members.unine.ch/jacques.savoy/clef/BengaliStemmerLight.java.txt</i>
/// </para>
/// </summary>
internal class BengaliStemmer
{
    internal virtual int Stem(char[] buffer, int len)
    {
        // 8
        if (len > 9 && (EndsWith(buffer, len, "িয়াছিলাম") || EndsWith(buffer, len, "িতেছিলাম") || EndsWith(buffer, len, "িতেছিলেন") || EndsWith(buffer, len, "ইতেছিলেন") || EndsWith(buffer, len, "িয়াছিলেন") || EndsWith(buffer, len, "ইয়াছিলেন")))
            return len - 8;
        // 7
        if ((len > 8) && (EndsWith(buffer, len, "িতেছিলি") || EndsWith(buffer, len, "িতেছিলে") || EndsWith(buffer, len, "িয়াছিলা") || EndsWith(buffer, len, "িয়াছিলে") || EndsWith(buffer, len, "িতেছিলা") || EndsWith(buffer, len, "িয়াছিলি") || EndsWith(buffer, len, "য়েদেরকে")))
            return len - 7;
        // 6
        if ((len > 7) && (EndsWith(buffer, len, "িতেছিস") || EndsWith(buffer, len, "িতেছেন") || EndsWith(buffer, len, "িয়াছিস") || EndsWith(buffer, len, "িয়াছেন") || EndsWith(buffer, len, "েছিলাম") || EndsWith(buffer, len, "েছিলেন") || EndsWith(buffer, len, "েদেরকে")))
            return len - 6;
        // 5
        if ((len > 6) && (EndsWith(buffer, len, "িতেছি") || EndsWith(buffer, len, "িতেছা") || EndsWith(buffer, len, "িতেছে") || EndsWith(buffer, len, "ছিলাম") || EndsWith(buffer, len, "ছিলেন") || EndsWith(buffer, len, "িয়াছি") || EndsWith(buffer, len, "িয়াছা") || EndsWith(buffer, len, "িয়াছে") || EndsWith(buffer, len, "েছিলে") || EndsWith(buffer, len, "েছিলা") || EndsWith(buffer, len, "য়েদের") || EndsWith(buffer, len, "দেরকে")))
            return len - 5;
        // 4
        if ((len > 5) && (EndsWith(buffer, len, "িলাম") || EndsWith(buffer, len, "িলেন") || EndsWith(buffer, len, "িতাম") || EndsWith(buffer, len, "িতেন") || EndsWith(buffer, len, "িবেন") || EndsWith(buffer, len, "ছিলি") || EndsWith(buffer, len, "ছিলে") || EndsWith(buffer, len, "ছিলা") || EndsWith(buffer, len, "তেছে") || EndsWith(buffer, len, "িতেছ") || EndsWith(buffer, len, "খানা") || EndsWith(buffer, len, "খানি") || EndsWith(buffer, len, "গুলো") || EndsWith(buffer, len, "গুলি") || EndsWith(buffer, len, "য়েরা") || EndsWith(buffer, len, "েদের")))
            return len - 4;
        // 3
        if ((len > 4) && (EndsWith(buffer, len, "লাম") || EndsWith(buffer, len, "িলি") || EndsWith(buffer, len, "ইলি") || EndsWith(buffer, len, "িলে") || EndsWith(buffer, len, "ইলে") || EndsWith(buffer, len, "লেন") || EndsWith(buffer, len, "িলা") || EndsWith(buffer, len, "ইলা") || EndsWith(buffer, len, "তাম") || EndsWith(buffer, len, "িতি") || EndsWith(buffer, len, "ইতি") || EndsWith(buffer, len, "িতে") || EndsWith(buffer, len, "ইতে") || EndsWith(buffer, len, "তেন") || EndsWith(buffer, len, "িতা") || EndsWith(buffer, len, "িবা") || EndsWith(buffer, len, "ইবা") || EndsWith(buffer, len, "িবি") || EndsWith(buffer, len, "ইবি") || EndsWith(buffer, len, "বেন") || EndsWith(buffer, len, "িবে") || EndsWith(buffer, len, "ইবে") || EndsWith(buffer, len, "ছেন") || EndsWith(buffer, len, "য়োন") || EndsWith(buffer, len, "য়ের") || EndsWith(buffer, len, "েরা") || EndsWith(buffer, len, "দের")))
            return len - 3;
        // 2
        if ((len > 3) && (EndsWith(buffer, len, "িস") || EndsWith(buffer, len, "েন") || EndsWith(buffer, len, "লি") || EndsWith(buffer, len, "লে") || EndsWith(buffer, len, "লা") || EndsWith(buffer, len, "তি") || EndsWith(buffer, len, "তে") || EndsWith(buffer, len, "তা") || EndsWith(buffer, len, "বি") || EndsWith(buffer, len, "বে") || EndsWith(buffer, len, "বা") || EndsWith(buffer, len, "ছি") || EndsWith(buffer, len, "ছা") || EndsWith(buffer, len, "ছে") || EndsWith(buffer, len, "ুন") || EndsWith(buffer, len, "ুক") || EndsWith(buffer, len, "টা") || EndsWith(buffer, len, "টি") || EndsWith(buffer, len, "নি") || EndsWith(buffer, len, "ের") || EndsWith(buffer, len, "তে") || EndsWith(buffer, len, "রা") || EndsWith(buffer, len, "কে")))
            return len - 2;
        // 1
        if ((len > 2) && (EndsWith(buffer, len, "ি") || EndsWith(buffer, len, "ী") || EndsWith(buffer, len, "া") || EndsWith(buffer, len, "ো") || EndsWith(buffer, len, "ে") || EndsWith(buffer, len, "ব") || EndsWith(buffer, len, "ত")))
            return len - 1;
        return len;
    }
}

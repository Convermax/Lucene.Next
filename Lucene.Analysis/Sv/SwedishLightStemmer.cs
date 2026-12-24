using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Sv;

/// <summary>
/// <para>
/// Light Stemmer for Swedish.
/// </para>
/// <para>
/// This stemmer implements the algorithm described in: <i>Report on CLEF-2003 Monolingual
/// Tracks</i> Jacques Savoy
/// </para>
/// </summary>
internal class SwedishLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len > 4 && s[len - 1] == 's')
            len--;
        if (len > 7 && (EndsWith(s, len, "elser") || EndsWith(s, len, "heten")))
            return len - 5;
        if (len > 6 && (EndsWith(s, len, "arne") || EndsWith(s, len, "erna") || EndsWith(s, len, "ande") || EndsWith(s, len, "else") || EndsWith(s, len, "aste") || EndsWith(s, len, "orna") || EndsWith(s, len, "aren")))
            return len - 4;
        if (len > 5 && (EndsWith(s, len, "are") || EndsWith(s, len, "ast") || EndsWith(s, len, "het")))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "ar") || EndsWith(s, len, "er") || EndsWith(s, len, "or") || EndsWith(s, len, "en") || EndsWith(s, len, "at") || EndsWith(s, len, "te") || EndsWith(s, len, "et")))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 't':
                case 'a':
                case 'e':
                case 'n':
                    return len - 1;
            }

        return len;
    }
}

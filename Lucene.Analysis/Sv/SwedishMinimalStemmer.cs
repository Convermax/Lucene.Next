using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Sv;

/// <summary>
/// Minimal Stemmer for Swedish. The algorithm is an adapted version of the SwedishLightStemmer, but
/// only stripping the most common plural suffixes for nouns: -ar/arne/arna/aren, -at, -er/erna, -et,
/// -or/orna, -en. We do not strip -an or -ans suffixes, since that would require a large dictionary
/// of exceptions.
/// </summary>
/// <remarks>Since: 9.0.0</remarks>
internal class SwedishMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len > 4 && s[len - 1] == 's')
            len--;
        if (len > 6 && (EndsWith(s, len, "arne") || EndsWith(s, len, "erna") || EndsWith(s, len, "arna") || EndsWith(s, len, "orna") || EndsWith(s, len, "aren")))
            return len - 4;
        if (len > 5 && EndsWith(s, len, "are"))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "ar") || EndsWith(s, len, "at") || EndsWith(s, len, "er") || EndsWith(s, len, "et") || EndsWith(s, len, "or") || EndsWith(s, len, "en")))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                case 'n':
                    return len - 1;
            }

        return len;
    }
}

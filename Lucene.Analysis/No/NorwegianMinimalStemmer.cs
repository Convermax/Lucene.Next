using static Lucene.Analysis.No.NorwegianLightStemmer;
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.No;

/// <summary>
/// <para>
/// Minimal Stemmer for Norwegian Bokmål (no-nb) and Nynorsk (no-nn)
/// </para>
/// <para>
/// Stems known plural forms for Norwegian nouns only, together with genitiv -s
/// </para>
/// </summary>
internal class NorwegianMinimalStemmer
{
    internal readonly bool useBokmaal;
    internal readonly bool useNynorsk;
    /// <summary>
    /// Creates a new NorwegianMinimalStemmer
    /// </summary>
    /// <param name="flags">set to <see cref="NorwegianLightStemmer.Bokmaal"/>, <see cref="NorwegianLightStemmer.Nynorsk"/>, or both.</param>
    internal NorwegianMinimalStemmer(int flags)
    {
        if (flags <= 0 || flags > Bokmaal + Nynorsk)
        {
            throw new ArgumentException("invalid flags");
        }

        useBokmaal = (flags & Bokmaal) != 0;
        useNynorsk = (flags & Nynorsk) != 0;
    }

    internal virtual int Stem(char[] s, int len)
    {
        // Remove genitiv s
        if (len > 4 && s[len - 1] == 's')
            len--;
        if (len > 5 && (EndsWith(s, len, "ene") || (EndsWith(s, len, "ane") && useNynorsk)))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "er") || EndsWith(s, len, "en") || EndsWith(s, len, "et") || (EndsWith(s, len, "ar") && useNynorsk)))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                    return len - 1;
            }

        return len;
    }
}

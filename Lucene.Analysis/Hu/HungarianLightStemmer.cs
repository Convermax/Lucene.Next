using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Hu;

/// <summary>
/// <para>
/// Light Stemmer for Hungarian.
/// </para>
/// <para>
/// This stemmer implements the "UniNE" algorithm in: <i>Light Stemming Approaches for the French,
/// Portuguese, German and Hungarian Languages</i> Jacques Savoy
/// </para>
/// </summary>
internal class HungarianLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'á':
                    s[i] = 'a';
                    break;
                case 'ë':
                case 'é':
                    s[i] = 'e';
                    break;
                case 'í':
                    s[i] = 'i';
                    break;
                case 'ó':
                case 'ő':
                case 'õ':
                case 'ö':
                    s[i] = 'o';
                    break;
                case 'ú':
                case 'ű':
                case 'ũ':
                case 'û':
                case 'ü':
                    s[i] = 'u';
                    break;
            }

        len = RemoveCase(s, len);
        len = RemovePossessive(s, len);
        len = RemovePlural(s, len);
        return Normalize(s, len);
    }

    private int RemoveCase(char[] s, int len)
    {
        if (len > 6 && EndsWith(s, len, "kent"))
            return len - 4;
        if (len > 5)
        {
            if (EndsWith(s, len, "nak") || EndsWith(s, len, "nek") || EndsWith(s, len, "val") || EndsWith(s, len, "vel") || EndsWith(s, len, "ert") || EndsWith(s, len, "rol") || EndsWith(s, len, "ban") || EndsWith(s, len, "ben") || EndsWith(s, len, "bol") || EndsWith(s, len, "nal") || EndsWith(s, len, "nel") || EndsWith(s, len, "hoz") || EndsWith(s, len, "hez") || EndsWith(s, len, "tol"))
                return len - 3;
            if (EndsWith(s, len, "al") || EndsWith(s, len, "el"))
            {
                if (!IsVowel(s[len - 3]) && s[len - 3] == s[len - 4])
                    return len - 3;
            }
        }

        if (len > 4)
        {
            if (EndsWith(s, len, "at") || EndsWith(s, len, "et") || EndsWith(s, len, "ot") || EndsWith(s, len, "va") || EndsWith(s, len, "ve") || EndsWith(s, len, "ra") || EndsWith(s, len, "re") || EndsWith(s, len, "ba") || EndsWith(s, len, "be") || EndsWith(s, len, "ul") || EndsWith(s, len, "ig"))
                return len - 2;
            if ((EndsWith(s, len, "on") || EndsWith(s, len, "en")) && !IsVowel(s[len - 3]))
                return len - 2;
            switch (s[len - 1])
            {
                case 't':
                case 'n':
                    return len - 1;
                case 'a':
                case 'e':
                    if (s[len - 2] == s[len - 3] && !IsVowel(s[len - 2]))
                        return len - 2;
                    break;
            }
        }

        return len;
    }

    private int RemovePossessive(char[] s, int len)
    {
        if (len > 6)
        {
            if (!IsVowel(s[len - 5]) && (EndsWith(s, len, "atok") || EndsWith(s, len, "otok") || EndsWith(s, len, "etek")))
                return len - 4;
            if (EndsWith(s, len, "itek") || EndsWith(s, len, "itok"))
                return len - 4;
        }

        if (len > 5)
        {
            if (!IsVowel(s[len - 4]) && (EndsWith(s, len, "unk") || EndsWith(s, len, "tok") || EndsWith(s, len, "tek")))
                return len - 3;
            if (IsVowel(s[len - 4]) && EndsWith(s, len, "juk"))
                return len - 3;
            if (EndsWith(s, len, "ink"))
                return len - 3;
        }

        if (len > 4)
        {
            if (!IsVowel(s[len - 3]) && (EndsWith(s, len, "am") || EndsWith(s, len, "em") || EndsWith(s, len, "om") || EndsWith(s, len, "ad") || EndsWith(s, len, "ed") || EndsWith(s, len, "od") || EndsWith(s, len, "uk")))
                return len - 2;
            if (IsVowel(s[len - 3]) && (EndsWith(s, len, "nk") || EndsWith(s, len, "ja") || EndsWith(s, len, "je")))
                return len - 2;
            if (EndsWith(s, len, "im") || EndsWith(s, len, "id") || EndsWith(s, len, "ik"))
                return len - 2;
        }

        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                    if (!IsVowel(s[len - 2]))
                        return len - 1;
                    break;
                case 'm':
                case 'd':
                    if (IsVowel(s[len - 2]))
                        return len - 1;
                    break;
                case 'i':
                    return len - 1;
            }

        return len;
    }

    private int RemovePlural(char[] s, int len)
    {
        if (len > 3 && s[len - 1] == 'k')
            switch (s[len - 2])
            {
                case 'a':
                case 'o':
                case 'e':
                    if (len > 4)
                        return len - 2;
                    goto default;
                default:
                    return len - 1;
            }

        return len;
    }

    private int Normalize(char[] s, int len)
    {
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                case 'i':
                case 'o':
                    return len - 1;
            }

        return len;
    }

    private bool IsVowel(char ch)
    {
        switch (ch)
        {
            case 'a':
            case 'e':
            case 'i':
            case 'o':
            case 'u':
            case 'y':
                return true;
            default:
                return false;
        }
    }
}

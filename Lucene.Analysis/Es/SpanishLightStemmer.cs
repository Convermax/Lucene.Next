namespace Lucene.Analysis.Es;

/// <summary>
/// <para>
/// Light Stemmer for Spanish
/// </para>
/// <para>
/// This stemmer implements the algorithm described in: <i>Report on CLEF-2001 Experiments</i>
/// Jacques Savoy
/// </para>
/// </summary>
internal class SpanishLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 5)
            return len;
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'à':
                case 'á':
                case 'â':
                case 'ä':
                    s[i] = 'a';
                    break;
                case 'ò':
                case 'ó':
                case 'ô':
                case 'ö':
                    s[i] = 'o';
                    break;
                case 'è':
                case 'é':
                case 'ê':
                case 'ë':
                    s[i] = 'e';
                    break;
                case 'ù':
                case 'ú':
                case 'û':
                case 'ü':
                    s[i] = 'u';
                    break;
                case 'ì':
                case 'í':
                case 'î':
                case 'ï':
                    s[i] = 'i';
                    break;
            }

        switch (s[len - 1])
        {
            case 'o':
            case 'a':
            case 'e':
                return len - 1;
            case 's':
                if (s[len - 2] == 'e' && s[len - 3] == 's' && s[len - 4] == 'e')
                    return len - 2;
                if (s[len - 2] == 'e' && s[len - 3] == 'c')
                {
                    s[len - 3] = 'z';
                    return len - 2;
                }

                if (s[len - 2] == 'o' || s[len - 2] == 'a' || s[len - 2] == 'e')
                    return len - 2;
                break;
        }

        return len;
    }
}

namespace Lucene.Analysis.It;

/// <summary>
/// <para>
/// Light Stemmer for Italian.
/// </para>
/// <para>
/// This stemmer implements the algorithm described in: <i>Report on CLEF-2001 Experiments</i>
/// Jacques Savoy
/// </para>
/// </summary>
internal class ItalianLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 6)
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
            case 'e':
                if (s[len - 2] == 'i' || s[len - 2] == 'h')
                    return len - 2;
                else
                    return len - 1;
            case 'i':
                if (s[len - 2] == 'h' || s[len - 2] == 'i')
                    return len - 2;
                else
                    return len - 1;
            case 'a':
                if (s[len - 2] == 'i')
                    return len - 2;
                else
                    return len - 1;
            case 'o':
                if (s[len - 2] == 'i')
                    return len - 2;
                else
                    return len - 1;
        }

        return len;
    }
}

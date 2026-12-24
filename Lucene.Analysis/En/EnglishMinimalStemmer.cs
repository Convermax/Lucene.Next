namespace Lucene.Analysis.En;

/// <summary>
/// <para>
/// Minimal plural stemmer for English.
/// </para>
/// <para>
/// This stemmer implements the "S-Stemmer" from <i>How Effective Is Suffixing?</i> Donna Harman.
/// </para>
/// </summary>
internal class EnglishMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 3 || s[len - 1] != 's')
            return len;
        switch (s[len - 2])
        {
            case 'u':
            case 's':
                return len;
            case 'e':
                if (len > 3 && s[len - 3] == 'i' && s[len - 4] != 'a' && s[len - 4] != 'e')
                {
                    s[len - 3] = 'y';
                    return len - 2;
                }

                if (s[len - 3] == 'i' || s[len - 3] == 'a' || s[len - 3] == 'o' || s[len - 3] == 'e')
                    return len;
                goto default;
            default:
                return len - 1;
        }
    }
}

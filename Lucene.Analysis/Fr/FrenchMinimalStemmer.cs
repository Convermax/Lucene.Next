namespace Lucene.Analysis.Fr;

/// <summary>
/// <para>
/// Light Stemmer for French.
/// </para>
/// <para>
/// This stemmer implements the following algorithm: <i>A Stemming procedure and stopword list for
/// general French corpora.</i> Jacques Savoy.
/// </para>
/// </summary>
internal class FrenchMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 6)
            return len;
        if (s[len - 1] == 'x')
        {
            if (s[len - 3] == 'a' && s[len - 2] == 'u')
                s[len - 2] = 'l';
            return len - 1;
        }

        if (s[len - 1] == 's')
            len--;
        if (s[len - 1] == 'r')
            len--;
        if (s[len - 1] == 'e')
            len--;
        if (s[len - 1] == 'é')
            len--;
        if (s[len - 1] == s[len - 2] && Character.IsLetter(s[len - 1]))
            len--;
        return len;
    }
}

using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Ar;

/// <summary>
/// <para>
/// Stemmer for Arabic.
/// </para>
/// <para>
/// Stemming is done in-place for efficiency, operating on a termbuffer.
/// </para>
/// <para>
/// Stemming is defined as:
/// </para>
/// <list type="bullet">
/// <item><description>Removal of attached definite article, conjunction, and prepositions.</description></item>
/// <item><description>Stemming of common suffixes.</description></item>
/// </list>
/// </summary>
internal class ArabicStemmer
{
    internal static readonly char Alef = 'ا';
    internal static readonly char Beh = 'ب';
    internal static readonly char TehMarbuta = 'ة';
    internal static readonly char Teh = 'ت';
    internal static readonly char Feh = 'ف';
    internal static readonly char Kaf = 'ك';
    internal static readonly char Lam = 'ل';
    internal static readonly char Noon = 'ن';
    internal static readonly char Heh = 'ه';
    internal static readonly char Waw = 'و';
    internal static readonly char Yeh = 'ي';
    internal static readonly char[][] prefixes = new[]
    {
        ("" + Alef + Lam).ToCharArray(),
        ("" + Waw + Alef + Lam).ToCharArray(),
        ("" + Beh + Alef + Lam).ToCharArray(),
        ("" + Kaf + Alef + Lam).ToCharArray(),
        ("" + Feh + Alef + Lam).ToCharArray(),
        ("" + Lam + Lam).ToCharArray(),
        ("" + Waw).ToCharArray()
    };
    internal static readonly char[][] suffixes = new[]
    {
        ("" + Heh + Alef).ToCharArray(),
        ("" + Alef + Noon).ToCharArray(),
        ("" + Alef + Teh).ToCharArray(),
        ("" + Waw + Noon).ToCharArray(),
        ("" + Yeh + Noon).ToCharArray(),
        ("" + Yeh + Heh).ToCharArray(),
        ("" + Yeh + TehMarbuta).ToCharArray(),
        ("" + Heh).ToCharArray(),
        ("" + TehMarbuta).ToCharArray(),
        ("" + Yeh).ToCharArray()
    };
    /// <summary>
    /// Stem an input buffer of Arabic text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Stem(char[] s, int len)
    {
        len = StemPrefix(s, len);
        len = StemSuffix(s, len);
        return len;
    }

    /// <summary>
    /// Stem a prefix off an Arabic word.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new length of input buffer after stemming.</returns>
    internal virtual int StemPrefix(char[] s, int len)
    {
        for (int i = 0; i < prefixes.Length; i++)
            if (StartsWithCheckLength(s, len, prefixes[i]))
                return DeleteN(s, 0, len, prefixes[i].Length);
        return len;
    }

    /// <summary>
    /// Stem suffix(es) off an Arabic word.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new length of input buffer after stemming</returns>
    internal virtual int StemSuffix(char[] s, int len)
    {
        for (int i = 0; i < suffixes.Length; i++)
            if (EndsWithCheckLength(s, len, suffixes[i]))
                len = DeleteN(s, len - suffixes[i].Length, len, suffixes[i].Length);
        return len;
    }

    /// <summary>
    /// Returns true if the prefix matches and can be stemmed
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "prefix">prefix to check</param>
    /// <returns>true if the prefix matches and can be stemmed</returns>
    internal virtual bool StartsWithCheckLength(char[] s, int len, char[] prefix)
    {
        if (prefix.Length == 1 && len < 4)
        {
            // wa- prefix requires at least 3 characters
            return false;
        }
        else if (len < prefix.Length + 2)
        {
            // other prefixes require only 2.
            return false;
        }
        else
        {
            for (int i = 0; i < prefix.Length; i++)
            {
                if (s[i] != prefix[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Returns true if the suffix matches and can be stemmed
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "suffix">suffix to check</param>
    /// <returns>true if the suffix matches and can be stemmed</returns>
    internal virtual bool EndsWithCheckLength(char[] s, int len, char[] suffix)
    {
        if (len < suffix.Length + 2)
        {
            // all suffixes require at least 2 characters after stemming
            return false;
        }
        else
        {
            for (int i = 0; i < suffix.Length; i++)
            {
                if (s[len - suffix.Length + i] != suffix[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}

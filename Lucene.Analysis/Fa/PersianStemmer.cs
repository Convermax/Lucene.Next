using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Fa;

/// <summary>
/// <para>
/// Stemmer for Persian.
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
internal class PersianStemmer
{
    private static readonly char ALEF = 'ا';
    private static readonly char HEH = 'ه';
    private static readonly char TEH = 'ت';
    private static readonly char REH = 'ر';
    private static readonly char NOON = 'ن';
    private static readonly char YEH = 'ي';
    // ZERO WIDTH NON-JOINER character
    private static readonly char ZWNJ = '‌';
    private static readonly char[][] suffixes = new[]
    {
        ("" + ALEF + TEH).ToCharArray(),
        ("" + ALEF + NOON).ToCharArray(),
        ("" + TEH + REH + YEH + NOON).ToCharArray(),
        ("" + TEH + REH).ToCharArray(),
        ("" + YEH + YEH).ToCharArray(),
        ("" + YEH).ToCharArray(),
        ("" + HEH + ALEF).ToCharArray(),
        ("" + ZWNJ).ToCharArray()
    };
    /// <summary>
    /// Stem an input buffer of Persian text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Stem(char[] s, int len)
    {
        len = StemSuffix(s, len);
        return len;
    }

    /// <summary>
    /// Stem suffix(es) off a Persian word.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new length of input buffer after stemming</returns>
    private int StemSuffix(char[] s, int len)
    {
        foreach (char[] suffix in suffixes)
        {
            if (EndsWithCheckLength(s, len, suffix))
            {
                len = DeleteN(s, len - suffix.Length, len, suffix.Length);
            }
        }

        return len;
    }

    /// <summary>
    /// Returns true if the suffix matches and can be stemmed
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "suffix">suffix to check</param>
    /// <returns>true if the suffix matches and can be stemmed</returns>
    private bool EndsWithCheckLength(char[] s, int len, char[] suffix)
    {
        if (len < suffix.Length + 2)
        {
            // all suffixes require at least 2 characters after stemming
            return false;
        }

        return Arrays.Equals(s, len - suffix.Length, len, suffix, 0, suffix.Length);
    }
}

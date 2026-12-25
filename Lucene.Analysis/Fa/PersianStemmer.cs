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
    private static readonly char Alef = 'ا';
    private static readonly char Heh = 'ه';
    private static readonly char Teh = 'ت';
    private static readonly char Reh = 'ر';
    private static readonly char Noon = 'ن';
    private static readonly char Yeh = 'ي';
    // ZERO WIDTH NON-JOINER character
    private static readonly char Zwnj = '‌';
    private static readonly char[][] suffixes = new[]
    {
        ("" + Alef + Teh).ToCharArray(),
        ("" + Alef + Noon).ToCharArray(),
        ("" + Teh + Reh + Yeh + Noon).ToCharArray(),
        ("" + Teh + Reh).ToCharArray(),
        ("" + Yeh + Yeh).ToCharArray(),
        ("" + Yeh).ToCharArray(),
        ("" + Heh + Alef).ToCharArray(),
        ("" + Zwnj).ToCharArray()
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

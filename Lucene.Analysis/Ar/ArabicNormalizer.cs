using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Ar;

/// <summary>
/// <para>
/// Normalizer for Arabic.
/// </para>
/// <para>
/// Normalization is done in-place for efficiency, operating on a termbuffer.
/// </para>
/// <para>
/// Normalization is defined as:
/// </para>
/// <list type="bullet">
/// <item><description>Normalization of hamza with alef seat to a bare alef.</description></item>
/// <item><description>Normalization of teh marbuta to heh</description></item>
/// <item><description>Normalization of dotless yeh (alef maksura) to yeh.</description></item>
/// <item><description>Removal of Arabic diacritics (the harakat)</description></item>
/// <item><description>Removal of tatweel (stretching character).</description></item>
/// </list>
/// </summary>
internal class ArabicNormalizer
{
    internal const char ALEF = 'ا';
    internal const char ALEF_MADDA = 'آ';
    internal const char ALEF_HAMZA_ABOVE = 'أ';
    internal const char ALEF_HAMZA_BELOW = 'إ';
    internal const char YEH = 'ي';
    internal const char DOTLESS_YEH = 'ى';
    internal const char TEH_MARBUTA = 'ة';
    internal const char HEH = 'ه';
    internal const char TATWEEL = 'ـ';
    internal const char FATHATAN = 'ً';
    internal const char DAMMATAN = 'ٌ';
    internal const char KASRATAN = 'ٍ';
    internal const char FATHA = 'َ';
    internal const char DAMMA = 'ُ';
    internal const char KASRA = 'ِ';
    internal const char SHADDA = 'ّ';
    internal const char SUKUN = 'ْ';
    /// <summary>
    /// Normalize an input buffer of Arabic text
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Normalize(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case ALEF_MADDA:
                case ALEF_HAMZA_ABOVE:
                case ALEF_HAMZA_BELOW:
                    s[i] = ALEF;
                    break;
                case DOTLESS_YEH:
                    s[i] = YEH;
                    break;
                case TEH_MARBUTA:
                    s[i] = HEH;
                    break;
                case TATWEEL:
                case KASRATAN:
                case DAMMATAN:
                case FATHATAN:
                case FATHA:
                case DAMMA:
                case KASRA:
                case SHADDA:
                case SUKUN:
                    len = Delete(s, i, len);
                    i--;
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}

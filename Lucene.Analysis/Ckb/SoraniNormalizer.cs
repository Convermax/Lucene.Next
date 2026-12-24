using System.Globalization;
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Ckb;

/// <summary>
/// <para>
/// Normalizes the Unicode representation of Sorani text.
/// </para>
/// <para>
/// Normalization consists of:
/// </para>
/// <list type="bullet">
/// <item><description>Alternate forms of 'y' (0064, 0649) are converted to 06CC (FARSI YEH)</description></item>
/// <item><description>Alternate form of 'k' (0643) is converted to 06A9 (KEHEH)</description></item>
/// <item><description>Alternate forms of vowel 'e' (0647+200C, word-final 0647, 0629) are converted to 06D5 (AE)</description></item>
/// <item><description>Alternate (joining) form of 'h' (06BE) is converted to 0647</description></item>
/// <item><description>Alternate forms of 'rr' (0692, word-initial 0631) are converted to 0695 (REH WITH SMALL V
///       BELOW)</description></item>
/// <item><description>Harakat, tatweel, and formatting characters such as directional controls are removed.</description></item>
/// </list>
/// </summary>
internal class SoraniNormalizer
{
    internal const char YEH = 'ي';
    internal const char DOTLESS_YEH = 'ى';
    internal const char FARSI_YEH = 'ی';
    internal const char KAF = 'ك';
    internal const char KEHEH = 'ک';
    internal const char HEH = 'ه';
    internal const char AE = 'ە';
    internal const char ZWNJ = '‌';
    internal const char HEH_DOACHASHMEE = 'ھ';
    internal const char TEH_MARBUTA = 'ة';
    internal const char REH = 'ر';
    internal const char RREH = 'ڕ';
    internal const char RREH_ABOVE = 'ڒ';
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
    /// Normalize an input buffer of Sorani text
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
                case YEH:
                case DOTLESS_YEH:
                    s[i] = FARSI_YEH;
                    break;
                case KAF:
                    s[i] = KEHEH;
                    break;
                case ZWNJ:
                    if (i > 0 && s[i - 1] == HEH)
                    {
                        s[i - 1] = AE;
                    }

                    len = Delete(s, i, len);
                    i--;
                    break;
                case HEH:
                    if (i == len - 1)
                    {
                        s[i] = AE;
                    }

                    break;
                case TEH_MARBUTA:
                    s[i] = AE;
                    break;
                case HEH_DOACHASHMEE:
                    s[i] = HEH;
                    break;
                case REH:
                    if (i == 0)
                    {
                        s[i] = RREH;
                    }

                    break;
                case RREH_ABOVE:
                    s[i] = RREH;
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
                    if (Character.GetType(s[i]) == UnicodeCategory.Format)
                    {
                        len = Delete(s, i, len);
                        i--;
                    }

                    break;
            }
        }

        return len;
    }
}

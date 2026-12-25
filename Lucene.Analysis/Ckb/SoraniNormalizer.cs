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
    internal const char Yeh = 'ي';
    internal const char DotlessYeh = 'ى';
    internal const char FarsiYeh = 'ی';
    internal const char Kaf = 'ك';
    internal const char Keheh = 'ک';
    internal const char Heh = 'ه';
    internal const char Ae = 'ە';
    internal const char Zwnj = '‌';
    internal const char HehDoachashmee = 'ھ';
    internal const char TehMarbuta = 'ة';
    internal const char Reh = 'ر';
    internal const char Rreh = 'ڕ';
    internal const char RrehAbove = 'ڒ';
    internal const char Tatweel = 'ـ';
    internal const char Fathatan = 'ً';
    internal const char Dammatan = 'ٌ';
    internal const char Kasratan = 'ٍ';
    internal const char Fatha = 'َ';
    internal const char Damma = 'ُ';
    internal const char Kasra = 'ِ';
    internal const char Shadda = 'ّ';
    internal const char Sukun = 'ْ';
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
                case Yeh:
                case DotlessYeh:
                    s[i] = FarsiYeh;
                    break;
                case Kaf:
                    s[i] = Keheh;
                    break;
                case Zwnj:
                    if (i > 0 && s[i - 1] == Heh)
                    {
                        s[i - 1] = Ae;
                    }

                    len = Delete(s, i, len);
                    i--;
                    break;
                case Heh:
                    if (i == len - 1)
                    {
                        s[i] = Ae;
                    }

                    break;
                case TehMarbuta:
                    s[i] = Ae;
                    break;
                case HehDoachashmee:
                    s[i] = Heh;
                    break;
                case Reh:
                    if (i == 0)
                    {
                        s[i] = Rreh;
                    }

                    break;
                case RrehAbove:
                    s[i] = Rreh;
                    break;
                case Tatweel:
                case Kasratan:
                case Dammatan:
                case Fathatan:
                case Fatha:
                case Damma:
                case Kasra:
                case Shadda:
                case Sukun:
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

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
    internal const char Alef = 'ا';
    internal const char AlefMadda = 'آ';
    internal const char AlefHamzaAbove = 'أ';
    internal const char AlefHamzaBelow = 'إ';
    internal const char Yeh = 'ي';
    internal const char DotlessYeh = 'ى';
    internal const char TehMarbuta = 'ة';
    internal const char Heh = 'ه';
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
                case AlefMadda:
                case AlefHamzaAbove:
                case AlefHamzaBelow:
                    s[i] = Alef;
                    break;
                case DotlessYeh:
                    s[i] = Yeh;
                    break;
                case TehMarbuta:
                    s[i] = Heh;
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
                    break;
            }
        }

        return len;
    }
}

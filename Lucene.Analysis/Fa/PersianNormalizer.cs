using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Fa;

/// <summary>
/// <para>
/// Normalizer for Persian.
/// </para>
/// <para>
/// Normalization is done in-place for efficiency, operating on a termbuffer.
/// </para>
/// <para>
/// Normalization is defined as:
/// </para>
/// <list type="bullet">
/// <item><description>Normalization of various heh + hamza forms and heh goal to heh.</description></item>
/// <item><description>Normalization of farsi yeh and yeh barree to arabic yeh</description></item>
/// <item><description>Normalization of persian keheh to arabic kaf</description></item>
/// </list>
/// </summary>
internal class PersianNormalizer
{
    internal const char Yeh = 'ي';
    internal const char FarsiYeh = 'ی';
    internal const char YehBarree = 'ے';
    internal const char Keheh = 'ک';
    internal const char Kaf = 'ك';
    internal const char HamzaAbove = 'ٔ';
    internal const char HehYeh = 'ۀ';
    internal const char HehGoal = 'ہ';
    internal const char Heh = 'ه';
    /// <summary>
    /// Normalize an input buffer of Persian text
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
                case FarsiYeh:
                case YehBarree:
                    s[i] = Yeh;
                    break;
                case Keheh:
                    s[i] = Kaf;
                    break;
                case HehYeh:
                case HehGoal:
                    s[i] = Heh;
                    break;
                case HamzaAbove:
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

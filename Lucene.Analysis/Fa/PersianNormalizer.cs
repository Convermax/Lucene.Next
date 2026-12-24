using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Fa;

internal class PersianNormalizer
{
    internal const char YEH = 'ي';
    internal const char FARSI_YEH = 'ی';
    internal const char YEH_BARREE = 'ے';
    internal const char KEHEH = 'ک';
    internal const char KAF = 'ك';
    internal const char HAMZA_ABOVE = 'ٔ';
    internal const char HEH_YEH = 'ۀ';
    internal const char HEH_GOAL = 'ہ';
    internal const char HEH = 'ه';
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
                case FARSI_YEH:
                case YEH_BARREE:
                    s[i] = YEH;
                    break;
                case KEHEH:
                    s[i] = KAF;
                    break;
                case HEH_YEH:
                case HEH_GOAL:
                    s[i] = HEH;
                    break;
                case HAMZA_ABOVE:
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

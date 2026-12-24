using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Te;

/// <summary>
/// <para>
/// Normalizer for Telugu.
/// </para>
/// <para>
/// Normalizes text to remove some differences in spelling variations.
/// </para>
/// </summary>
/// <remarks>Since: 9.0.0</remarks>
internal class TeluguNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Telugu text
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
                case 'ఀ':
                case 'ఁ':
                    // ం
                    s[i] = 'ం';
                    break;
                case 'ః':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case '‍':
                case '‌':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ఔ':
                    // ఓ
                    s[i] = 'ఓ';
                    break;
                case 'ఐ':
                    // ఏ
                    s[i] = 'ఏ';
                    break;
                case 'ఆ':
                    // అ
                    s[i] = 'అ';
                    break;
                case 'ఈ':
                    // ఇ
                    s[i] = 'ఇ';
                    break;
                case 'ఊ':
                    // ఉ
                    s[i] = 'ఉ';
                    break;
                case 'ీ':
                    // ి
                    s[i] = 'ి';
                    break;
                case 'ూ':
                    // ు
                    s[i] = 'ు';
                    break;
                case 'ే':
                    // ె
                    s[i] = 'ె';
                    break;
                case 'ో':
                    // ొ
                    s[i] = 'ొ';
                    break;
                case 'ె':
                    if (i + 1 < len && s[i + 1] == 'ౖ')
                    {
                        s[i] = 'ై';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                case 'ఒ':
                    if (i + 1 < len && s[i + 1] == 'ౕ')
                    {
                        // (ఒ + ౕ) -> oo (ఓ)
                        s[i] = 'ఓ';
                        len = Delete(s, i + 1, len);
                    }
                    else if (i + 1 < len && s[i + 1] == 'ౌ')
                    {
                        // (ఒ + ౌ) -> au (ఔ)
                        s[i] = 'ఔ';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                default:
                    break;
            }
        }

        return len;
    }
}

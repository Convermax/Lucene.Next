using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Hi;

/// <summary>
/// <para>
/// Normalizer for Hindi.
/// </para>
/// <para>
/// Normalizes text to remove some differences in spelling variations.
/// </para>
/// <para>
/// Implements the Hindi-language specific algorithm specified in: <i>Word normalization in Indian
/// languages</i> Prasad Pingali and Vasudeva Varma.
/// http://web2py.iiit.ac.in/publications/default/download/inproceedings.pdf.3fe5b38c-02ee-41ce-9a8f-3e745670be32.pdf
/// </para>
/// <para>
/// with the following additions from <i>Hindi CLIR in Thirty Days</i> Leah S. Larkey, Margaret E.
/// Connell, and Nasreen AbdulJaleel. http://maroo.cs.umass.edu/pub/web/getpdf.php?id=454:
/// </para>
/// <list type="bullet">
/// <item><description>Internal Zero-width joiner and Zero-width non-joiners are removed</description></item>
/// <item><description>In addition to chandrabindu, NA+halant is normalized to anusvara</description></item>
/// </list>
/// </summary>
internal class HindiNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Hindi text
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
                case 'न':
                    if (i + 1 < len && s[i + 1] == '्')
                    {
                        s[i] = 'ं';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                case 'ँ':
                    s[i] = 'ं';
                    break;
                case '़':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ऩ':
                    s[i] = 'न';
                    break;
                case 'ऱ':
                    s[i] = 'र';
                    break;
                case 'ऴ':
                    s[i] = 'ळ';
                    break;
                case 'क़':
                    s[i] = 'क';
                    break;
                case 'ख़':
                    s[i] = 'ख';
                    break;
                case 'ग़':
                    s[i] = 'ग';
                    break;
                case 'ज़':
                    s[i] = 'ज';
                    break;
                case 'ड़':
                    s[i] = 'ड';
                    break;
                case 'ढ़':
                    s[i] = 'ढ';
                    break;
                case 'फ़':
                    s[i] = 'फ';
                    break;
                case 'य़':
                    s[i] = 'य';
                    break;
                case '‍':
                case '‌':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case '्':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ॅ':
                case 'ॆ':
                    s[i] = 'े';
                    break;
                case 'ॉ':
                case 'ॊ':
                    s[i] = 'ो';
                    break;
                case 'ऍ':
                case 'ऎ':
                    s[i] = 'ए';
                    break;
                case 'ऑ':
                case 'ऒ':
                    s[i] = 'ओ';
                    break;
                case 'ॲ':
                    s[i] = 'अ';
                    break;
                case 'आ':
                    s[i] = 'अ';
                    break;
                case 'ई':
                    s[i] = 'इ';
                    break;
                case 'ऊ':
                    s[i] = 'उ';
                    break;
                case 'ॠ':
                    s[i] = 'ऋ';
                    break;
                case 'ॡ':
                    s[i] = 'ऌ';
                    break;
                case 'ऐ':
                    s[i] = 'ए';
                    break;
                case 'औ':
                    s[i] = 'ओ';
                    break;
                case 'ी':
                    s[i] = 'ि';
                    break;
                case 'ू':
                    s[i] = 'ु';
                    break;
                case 'ॄ':
                    s[i] = 'ृ';
                    break;
                case 'ॣ':
                    s[i] = 'ॢ';
                    break;
                case 'ै':
                    s[i] = 'े';
                    break;
                case 'ौ':
                    s[i] = 'ो';
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}

using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Bn;

/// <summary>
/// <para>
/// Normalizer for Bengali.
/// </para>
/// <para>
/// Implements the Bengali-language specific algorithm specified in: <i>A Double Metaphone
/// encoding for Bangla and its application in spelling checker</i> Naushad UzZaman and Mumit Khan.
/// http://www.panl10n.net/english/final%20reports/pdf%20files/Bangladesh/BAN16.pdf
/// </para>
/// </summary>
internal class BengaliNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Bengali text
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
                case 'ঁ':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ী':
                    s[i] = 'ি';
                    break;
                case 'ূ':
                    s[i] = 'ু';
                    break;
                case 'ক':
                    if (i + 2 < len && s[i + 1] == '্' && s[i + 2] == 'ি')
                    {
                        if (i == 0)
                        {
                            s[i] = 'খ';
                            len = Delete(s, i + 2, len);
                            len = Delete(s, i + 1, len);
                        }
                        else
                        {
                            s[i + 1] = 'খ';
                            len = Delete(s, i + 2, len);
                        }
                    }

                    break;
                case 'ঙ':
                    s[i] = 'ং';
                    break;
                case 'য':
                    if (i - 2 == 0 && s[i - 1] == '্')
                    {
                        s[i - 1] = 'ে';
                        if (i + 1 < len && s[i + 1] == 'া')
                        {
                            len = Delete(s, i + 1, len);
                        }

                        len = Delete(s, i, len);
                        i--;
                    }
                    else if (i - 1 >= 0 && s[i - 1] == '্')
                    {
                        len = Delete(s, i, len);
                        len = Delete(s, i - 1, len);
                        i -= 2;
                    }

                    break;
                case 'ব':
                    if ((i >= 1 && s[i - 1] != '্') || i == 0)
                    {
                        break;
                    }

                    if (i - 2 == 0)
                    {
                        len = Delete(s, i, len);
                        len = Delete(s, i - 1, len);
                        i -= 2;
                    }
                    else if (i - 5 >= 0 && s[i - 3] == '্')
                    {
                        len = Delete(s, i, len);
                        len = Delete(s, i - 1, len);
                        i -= 2;
                    }
                    else if (i - 2 >= 0)
                    {
                        s[i - 1] = s[i - 2];
                        len = Delete(s, i, len);
                        i--;
                    }

                    break;
                case 'ঃ':
                    if (i == len - 1)
                    {
                        if (len <= 3)
                        {
                            s[i] = 'হ';
                        }
                        else
                        {
                            len = Delete(s, i, len);
                        }
                    }
                    else
                    {
                        s[i] = s[i + 1];
                    }

                    break;
                case 'শ':
                case 'ষ':
                    s[i] = 'স';
                    break;
                case 'ণ':
                    s[i] = 'ন';
                    break;
                case 'ড়':
                case 'ঢ়':
                    s[i] = 'র';
                    break;
                case 'ৎ':
                    s[i] = 'ত';
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}

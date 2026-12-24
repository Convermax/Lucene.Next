using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Ckb;

/// <summary>
/// Light stemmer for Sorani
/// </summary>
internal class SoraniStemmer
{
    /// <summary>
    /// Stem an input buffer of Sorani text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Stem(char[] s, int len)
    {
        // postposition
        if (len > 5 && EndsWith(s, len, "دا"))
        {
            len -= 2;
        }
        else if (len > 4 && EndsWith(s, len, "نا"))
        {
            len--;
        }
        else if (len > 6 && EndsWith(s, len, "ەوە"))
        {
            len -= 3;
        }

        // possessive pronoun
        if (len > 6 && (EndsWith(s, len, "مان") || EndsWith(s, len, "یان") || EndsWith(s, len, "تان")))
        {
            len -= 3;
        }

        // indefinite singular ezafe
        if (len > 6 && EndsWith(s, len, "ێکی"))
        {
            return len - 3;
        }
        else if (len > 7 && EndsWith(s, len, "یەکی"))
        {
            return len - 4;
        }

        // indefinite singular
        if (len > 5 && EndsWith(s, len, "ێک"))
        {
            return len - 2;
        }
        else if (len > 6 && EndsWith(s, len, "یەک"))
        {
            return len - 3;
        }
        else // definite singular
            if (len > 6 && EndsWith(s, len, "ەکە"))
            {
                return len - 3;
            }
            else if (len > 5 && EndsWith(s, len, "کە"))
            {
                return len - 2;
            }
            else // definite plural
                if (len > 7 && EndsWith(s, len, "ەکان"))
                {
                    return len - 4;
                }
                else if (len > 6 && EndsWith(s, len, "کان"))
                {
                    return len - 3;
                }
                else // indefinite plural ezafe
                    if (len > 7 && EndsWith(s, len, "یانی"))
                    {
                        return len - 4;
                    }
                    else if (len > 6 && EndsWith(s, len, "انی"))
                    {
                        return len - 3;
                    }
                    else // indefinite plural
                        if (len > 6 && EndsWith(s, len, "یان"))
                        {
                            return len - 3;
                        }
                        else if (len > 5 && EndsWith(s, len, "ان"))
                        {
                            return len - 2;
                        }
                        else // demonstrative plural
                            if (len > 7 && EndsWith(s, len, "یانە"))
                            {
                                return len - 4;
                            }
                            else if (len > 6 && EndsWith(s, len, "انە"))
                            {
                                return len - 3;
                            }
                            else // demonstrative singular
                                if (len > 5 && (EndsWith(s, len, "ایە") || EndsWith(s, len, "ەیە")))
                                {
                                    return len - 2;
                                }
                                else if (len > 4 && EndsWith(s, len, "ە"))
                                {
                                    return len - 1;
                                }
                                else // absolute singular ezafe
                                    if (len > 4 && EndsWith(s, len, "ی"))
                                    {
                                        return len - 1;
                                    }

        return len;
    }
}

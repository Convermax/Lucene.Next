using System.Globalization;

namespace Lucene.Analysis.Br;

/// <summary>
/// A stemmer for Brazilian Portuguese words.
/// </summary>
internal class BrazilianStemmer
{
    private static readonly CultureInfo locale = CultureInfo.GetCultureInfo("pt-BR");
    /// <summary>
    /// Changed term
    /// </summary>
    private string TermName;
    private string Ct;
    private string R1;
    private string R2;
    private string Rv;
    public BrazilianStemmer()
    {
    }

    /// <summary>
    /// Stems the given term to an unique <c>discriminator</c>.
    /// </summary>
    /// <param name="term">The term that should be stemmed.</param>
    /// <returns>Discriminator for <c>term</c></returns>
    protected internal virtual string Stem(string term)
    {
        // altered the term
        bool altered = false;
        // creates CT
        CreateCT(term);
        if (!IsIndexable(Ct))
        {
            return null;
        }

        if (!IsStemmable(Ct))
        {
            return Ct;
        }

        R1 = GetR1(Ct);
        R2 = GetR1(R1);
        Rv = GetRV(Ct);
        TermName = term + ";" + Ct;
        altered = Step1();
        if (!altered)
        {
            altered = Step2();
        }

        if (altered)
        {
            Step3();
        }
        else
        {
            Step4();
        }

        Step5();
        return Ct;
    }

    /// <summary>
    /// Checks a term if it can be processed correctly.
    /// </summary>
    /// <returns>true if, and only if, the given term consists in letters.</returns>
    private bool IsStemmable(string term)
    {
        for (int c = 0; c < term.Length; c++)
        {
            // Discard terms that contain non-letter characters.
            if (!Character.IsLetter(term.CharAt(c)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks a term if it can be processed indexed.
    /// </summary>
    /// <returns>true if it can be indexed</returns>
    private bool IsIndexable(string term)
    {
        return (term.Length < 30) && (term.Length > 2);
    }

    /// <summary>
    /// See if string is 'a','e','i','o','u'
    /// </summary>
    /// <returns>true if is vowel</returns>
    private bool IsVowel(char value)
    {
        return (value == 'a') || (value == 'e') || (value == 'i') || (value == 'o') || (value == 'u');
    }

    /// <summary>
    /// <para>
    /// Gets R1
    /// </para>
    /// <para>
    /// R1 - is the region after the first non-vowel following a vowel, or is the null region at the
    /// end of the word if there is no such non-vowel.
    /// </para>
    /// </summary>
    /// <returns>null or a string representing R1</returns>
    private string GetR1(string value)
    {
        int i;
        int j;
        // be-safe !!!
        if (value == null)
        {
            return null;
        }

        // find 1st vowel
        i = value.Length - 1;
        for (j = 0; j < i; j++)
        {
            if (IsVowel(value.CharAt(j)))
            {
                break;
            }
        }

        if (!(j < i))
        {
            return null;
        }

        // find 1st non-vowel
        for (; j < i; j++)
        {
            if (!IsVowel(value.CharAt(j)))
            {
                break;
            }
        }

        if (!(j < i))
        {
            return null;
        }

        return value.Substring(j + 1);
    }

    /// <summary>
    /// <para>
    /// Gets RV
    /// </para>
    /// <para>
    /// RV - IF the second letter is a consonant, RV is the region after the next following vowel,
    /// </para>
    /// <para>
    /// OR if the first two letters are vowels, RV is the region after the next consonant,
    /// </para>
    /// <para>
    /// AND otherwise (consonant-vowel case) RV is the region after the third letter.
    /// </para>
    /// <para>
    /// BUT RV is the end of the word if this positions cannot be found.
    /// </para>
    /// </summary>
    /// <returns>null or a string representing RV</returns>
    private string GetRV(string value)
    {
        int i;
        int j;
        // be-safe !!!
        if (value == null)
        {
            return null;
        }

        i = value.Length - 1;
        // RV - IF the second letter is a consonant, RV is the region after
        //      the next following vowel,
        if ((i > 0) && !IsVowel(value.CharAt(1)))
        {
            // find 1st vowel
            for (j = 2; j < i; j++)
            {
                if (IsVowel(value.CharAt(j)))
                {
                    break;
                }
            }

            if (j < i)
            {
                return value.Substring(j + 1);
            }
        }

        // RV - OR if the first two letters are vowels, RV is the region
        //      after the next consonant,
        if ((i > 1) && IsVowel(value.CharAt(0)) && IsVowel(value.CharAt(1)))
        {
            // find 1st consoant
            for (j = 2; j < i; j++)
            {
                if (!IsVowel(value.CharAt(j)))
                {
                    break;
                }
            }

            if (j < i)
            {
                return value.Substring(j + 1);
            }
        }

        // RV - AND otherwise (consonant-vowel case) RV is the region after
        //      the third letter.
        if (i > 2)
        {
            return value.Substring(3);
        }

        return null;
    }

    /// <summary>
    /// 1) Turn to lowercase 2) Remove accents 3) ã -&gt; a ; õ -&gt; o 4) ç -&gt; c
    /// </summary>
    /// <returns>null or a string transformed</returns>
    private string ChangeTerm(string value)
    {
        int j;
        string r = "";
        // be-safe !!!
        if (value == null)
        {
            return null;
        }

        value = value.ToLowerCase(locale);
        for (j = 0; j < value.Length; j++)
        {
            if ((value.CharAt(j) == 'á') || (value.CharAt(j) == 'â') || (value.CharAt(j) == 'ã'))
            {
                r = r + "a";
                continue;
            }

            if ((value.CharAt(j) == 'é') || (value.CharAt(j) == 'ê'))
            {
                r = r + "e";
                continue;
            }

            if (value.CharAt(j) == 'í')
            {
                r = r + "i";
                continue;
            }

            if ((value.CharAt(j) == 'ó') || (value.CharAt(j) == 'ô') || (value.CharAt(j) == 'õ'))
            {
                r = r + "o";
                continue;
            }

            if ((value.CharAt(j) == 'ú') || (value.CharAt(j) == 'ü'))
            {
                r = r + "u";
                continue;
            }

            if (value.CharAt(j) == 'ç')
            {
                r = r + "c";
                continue;
            }

            if (value.CharAt(j) == 'ñ')
            {
                r = r + "n";
                continue;
            }

            r = r + value.CharAt(j);
        }

        return r;
    }

    /// <summary>
    /// Check if a string ends with a suffix
    /// </summary>
    /// <returns>true if the string ends with the specified suffix</returns>
    private bool Suffix(string value, string suffix)
    {
        // be-safe !!!
        if ((value == null) || (suffix == null))
        {
            return false;
        }

        if (suffix.Length > value.Length)
        {
            return false;
        }

        return value.EndsWith(suffix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Replace a string suffix by another
    /// </summary>
    /// <returns>the replaced String</returns>
    private string ReplaceSuffix(string value, string toReplace, string changeTo)
    {
        string vvalue;
        // be-safe !!!
        if ((value == null) || (toReplace == null) || (changeTo == null))
        {
            return value;
        }

        vvalue = RemoveSuffix(value, toReplace);
        if (value.Equals(vvalue))
        {
            return value;
        }
        else
        {
            return vvalue + changeTo;
        }
    }

    /// <summary>
    /// Remove a string suffix
    /// </summary>
    /// <returns>the String without the suffix</returns>
    private string RemoveSuffix(string value, string toRemove)
    {
        // be-safe !!!
        if ((value == null) || (toRemove == null) || !Suffix(value, toRemove))
        {
            return value;
        }

        return value.Substring(0, value.Length - toRemove.Length);
    }

    /// <summary>
    /// See if a suffix is preceded by a String
    /// </summary>
    /// <returns>true if the suffix is preceded</returns>
    private bool SuffixPreceded(string value, string suffix, string preceded)
    {
        // be-safe !!!
        if ((value == null) || (suffix == null) || (preceded == null) || !Suffix(value, suffix))
        {
            return false;
        }

        return Suffix(RemoveSuffix(value, suffix), preceded);
    }

    /// <summary>
    /// Creates CT (changed term) , substituting * 'ã' and 'õ' for 'a~' and 'o~'.
    /// </summary>
    private void CreateCT(string term)
    {
        Ct = ChangeTerm(term);
        if (Ct.Length < 2)
            return;
        // if the first character is ... , remove it
        if ((Ct.CharAt(0) == '"') || (Ct.CharAt(0) == '\'') || (Ct.CharAt(0) == '-') || (Ct.CharAt(0) == ',') || (Ct.CharAt(0) == ';') || (Ct.CharAt(0) == '.') || (Ct.CharAt(0) == '?') || (Ct.CharAt(0) == '!'))
        {
            Ct = Ct.Substring(1);
        }

        if (Ct.Length < 2)
            return;
        // if the last character is ... , remove it
        if ((Ct.CharAt(Ct.Length - 1) == '-') || (Ct.CharAt(Ct.Length - 1) == ',') || (Ct.CharAt(Ct.Length - 1) == ';') || (Ct.CharAt(Ct.Length - 1) == '.') || (Ct.CharAt(Ct.Length - 1) == '?') || (Ct.CharAt(Ct.Length - 1) == '!') || (Ct.CharAt(Ct.Length - 1) == '\'') || (Ct.CharAt(Ct.Length - 1) == '"'))
        {
            Ct = Ct.Substring(0, Ct.Length - 1);
        }
    }

    /// <summary>
    /// Standard suffix removal. Search for the longest among the following suffixes, and perform the
    /// following actions:
    /// </summary>
    /// <returns>false if no ending was removed</returns>
    private bool Step1()
    {
        if (Ct == null)
            return false;
        // suffix length = 7
        if (Suffix(Ct, "uciones") && Suffix(R2, "uciones"))
        {
            Ct = ReplaceSuffix(Ct, "uciones", "u");
            return true;
        }

        // suffix length = 6
        if (Ct.Length >= 6)
        {
            if (Suffix(Ct, "imentos") && Suffix(R2, "imentos"))
            {
                Ct = RemoveSuffix(Ct, "imentos");
                return true;
            }

            if (Suffix(Ct, "amentos") && Suffix(R2, "amentos"))
            {
                Ct = RemoveSuffix(Ct, "amentos");
                return true;
            }

            if (Suffix(Ct, "adores") && Suffix(R2, "adores"))
            {
                Ct = RemoveSuffix(Ct, "adores");
                return true;
            }

            if (Suffix(Ct, "adoras") && Suffix(R2, "adoras"))
            {
                Ct = RemoveSuffix(Ct, "adoras");
                return true;
            }

            if (Suffix(Ct, "logias") && Suffix(R2, "logias"))
            {
                Ct = ReplaceSuffix(Ct, "logias", "log");
                return true;
            }

            if (Suffix(Ct, "encias") && Suffix(R2, "encias"))
            {
                Ct = ReplaceSuffix(Ct, "encias", "ente");
                return true;
            }

            if (Suffix(Ct, "amente") && Suffix(R1, "amente"))
            {
                Ct = RemoveSuffix(Ct, "amente");
                return true;
            }

            if (Suffix(Ct, "idades") && Suffix(R2, "idades"))
            {
                Ct = RemoveSuffix(Ct, "idades");
                return true;
            }
        }

        // suffix length = 5
        if (Ct.Length >= 5)
        {
            if (Suffix(Ct, "acoes") && Suffix(R2, "acoes"))
            {
                Ct = RemoveSuffix(Ct, "acoes");
                return true;
            }

            if (Suffix(Ct, "imento") && Suffix(R2, "imento"))
            {
                Ct = RemoveSuffix(Ct, "imento");
                return true;
            }

            if (Suffix(Ct, "amento") && Suffix(R2, "amento"))
            {
                Ct = RemoveSuffix(Ct, "amento");
                return true;
            }

            if (Suffix(Ct, "adora") && Suffix(R2, "adora"))
            {
                Ct = RemoveSuffix(Ct, "adora");
                return true;
            }

            if (Suffix(Ct, "ismos") && Suffix(R2, "ismos"))
            {
                Ct = RemoveSuffix(Ct, "ismos");
                return true;
            }

            if (Suffix(Ct, "istas") && Suffix(R2, "istas"))
            {
                Ct = RemoveSuffix(Ct, "istas");
                return true;
            }

            if (Suffix(Ct, "logia") && Suffix(R2, "logia"))
            {
                Ct = ReplaceSuffix(Ct, "logia", "log");
                return true;
            }

            if (Suffix(Ct, "ucion") && Suffix(R2, "ucion"))
            {
                Ct = ReplaceSuffix(Ct, "ucion", "u");
                return true;
            }

            if (Suffix(Ct, "encia") && Suffix(R2, "encia"))
            {
                Ct = ReplaceSuffix(Ct, "encia", "ente");
                return true;
            }

            if (Suffix(Ct, "mente") && Suffix(R2, "mente"))
            {
                Ct = RemoveSuffix(Ct, "mente");
                return true;
            }

            if (Suffix(Ct, "idade") && Suffix(R2, "idade"))
            {
                Ct = RemoveSuffix(Ct, "idade");
                return true;
            }
        }

        // suffix length = 4
        if (Ct.Length >= 4)
        {
            if (Suffix(Ct, "acao") && Suffix(R2, "acao"))
            {
                Ct = RemoveSuffix(Ct, "acao");
                return true;
            }

            if (Suffix(Ct, "ezas") && Suffix(R2, "ezas"))
            {
                Ct = RemoveSuffix(Ct, "ezas");
                return true;
            }

            if (Suffix(Ct, "icos") && Suffix(R2, "icos"))
            {
                Ct = RemoveSuffix(Ct, "icos");
                return true;
            }

            if (Suffix(Ct, "icas") && Suffix(R2, "icas"))
            {
                Ct = RemoveSuffix(Ct, "icas");
                return true;
            }

            if (Suffix(Ct, "ismo") && Suffix(R2, "ismo"))
            {
                Ct = RemoveSuffix(Ct, "ismo");
                return true;
            }

            if (Suffix(Ct, "avel") && Suffix(R2, "avel"))
            {
                Ct = RemoveSuffix(Ct, "avel");
                return true;
            }

            if (Suffix(Ct, "ivel") && Suffix(R2, "ivel"))
            {
                Ct = RemoveSuffix(Ct, "ivel");
                return true;
            }

            if (Suffix(Ct, "ista") && Suffix(R2, "ista"))
            {
                Ct = RemoveSuffix(Ct, "ista");
                return true;
            }

            if (Suffix(Ct, "osos") && Suffix(R2, "osos"))
            {
                Ct = RemoveSuffix(Ct, "osos");
                return true;
            }

            if (Suffix(Ct, "osas") && Suffix(R2, "osas"))
            {
                Ct = RemoveSuffix(Ct, "osas");
                return true;
            }

            if (Suffix(Ct, "ador") && Suffix(R2, "ador"))
            {
                Ct = RemoveSuffix(Ct, "ador");
                return true;
            }

            if (Suffix(Ct, "ivas") && Suffix(R2, "ivas"))
            {
                Ct = RemoveSuffix(Ct, "ivas");
                return true;
            }

            if (Suffix(Ct, "ivos") && Suffix(R2, "ivos"))
            {
                Ct = RemoveSuffix(Ct, "ivos");
                return true;
            }

            if (Suffix(Ct, "iras") && Suffix(Rv, "iras") && SuffixPreceded(Ct, "iras", "e"))
            {
                Ct = ReplaceSuffix(Ct, "iras", "ir");
                return true;
            }
        }

        // suffix length = 3
        if (Ct.Length >= 3)
        {
            if (Suffix(Ct, "eza") && Suffix(R2, "eza"))
            {
                Ct = RemoveSuffix(Ct, "eza");
                return true;
            }

            if (Suffix(Ct, "ico") && Suffix(R2, "ico"))
            {
                Ct = RemoveSuffix(Ct, "ico");
                return true;
            }

            if (Suffix(Ct, "ica") && Suffix(R2, "ica"))
            {
                Ct = RemoveSuffix(Ct, "ica");
                return true;
            }

            if (Suffix(Ct, "oso") && Suffix(R2, "oso"))
            {
                Ct = RemoveSuffix(Ct, "oso");
                return true;
            }

            if (Suffix(Ct, "osa") && Suffix(R2, "osa"))
            {
                Ct = RemoveSuffix(Ct, "osa");
                return true;
            }

            if (Suffix(Ct, "iva") && Suffix(R2, "iva"))
            {
                Ct = RemoveSuffix(Ct, "iva");
                return true;
            }

            if (Suffix(Ct, "ivo") && Suffix(R2, "ivo"))
            {
                Ct = RemoveSuffix(Ct, "ivo");
                return true;
            }

            if (Suffix(Ct, "ira") && Suffix(Rv, "ira") && SuffixPreceded(Ct, "ira", "e"))
            {
                Ct = ReplaceSuffix(Ct, "ira", "ir");
                return true;
            }
        }

        // no ending was removed by step1
        return false;
    }

    /// <summary>
    /// <para>
    /// Verb suffixes.
    /// </para>
    /// <para>
    /// Search for the longest among the following suffixes in RV, and if found, delete.
    /// </para>
    /// </summary>
    /// <returns>false if no ending was removed</returns>
    private bool Step2()
    {
        if (Rv == null)
            return false;
        // suffix length = 7
        if (Rv.Length >= 7)
        {
            if (Suffix(Rv, "issemos"))
            {
                Ct = RemoveSuffix(Ct, "issemos");
                return true;
            }

            if (Suffix(Rv, "essemos"))
            {
                Ct = RemoveSuffix(Ct, "essemos");
                return true;
            }

            if (Suffix(Rv, "assemos"))
            {
                Ct = RemoveSuffix(Ct, "assemos");
                return true;
            }

            if (Suffix(Rv, "ariamos"))
            {
                Ct = RemoveSuffix(Ct, "ariamos");
                return true;
            }

            if (Suffix(Rv, "eriamos"))
            {
                Ct = RemoveSuffix(Ct, "eriamos");
                return true;
            }

            if (Suffix(Rv, "iriamos"))
            {
                Ct = RemoveSuffix(Ct, "iriamos");
                return true;
            }
        }

        // suffix length = 6
        if (Rv.Length >= 6)
        {
            if (Suffix(Rv, "iremos"))
            {
                Ct = RemoveSuffix(Ct, "iremos");
                return true;
            }

            if (Suffix(Rv, "eremos"))
            {
                Ct = RemoveSuffix(Ct, "eremos");
                return true;
            }

            if (Suffix(Rv, "aremos"))
            {
                Ct = RemoveSuffix(Ct, "aremos");
                return true;
            }

            if (Suffix(Rv, "avamos"))
            {
                Ct = RemoveSuffix(Ct, "avamos");
                return true;
            }

            if (Suffix(Rv, "iramos"))
            {
                Ct = RemoveSuffix(Ct, "iramos");
                return true;
            }

            if (Suffix(Rv, "eramos"))
            {
                Ct = RemoveSuffix(Ct, "eramos");
                return true;
            }

            if (Suffix(Rv, "aramos"))
            {
                Ct = RemoveSuffix(Ct, "aramos");
                return true;
            }

            if (Suffix(Rv, "asseis"))
            {
                Ct = RemoveSuffix(Ct, "asseis");
                return true;
            }

            if (Suffix(Rv, "esseis"))
            {
                Ct = RemoveSuffix(Ct, "esseis");
                return true;
            }

            if (Suffix(Rv, "isseis"))
            {
                Ct = RemoveSuffix(Ct, "isseis");
                return true;
            }

            if (Suffix(Rv, "arieis"))
            {
                Ct = RemoveSuffix(Ct, "arieis");
                return true;
            }

            if (Suffix(Rv, "erieis"))
            {
                Ct = RemoveSuffix(Ct, "erieis");
                return true;
            }

            if (Suffix(Rv, "irieis"))
            {
                Ct = RemoveSuffix(Ct, "irieis");
                return true;
            }
        }

        // suffix length = 5
        if (Rv.Length >= 5)
        {
            if (Suffix(Rv, "irmos"))
            {
                Ct = RemoveSuffix(Ct, "irmos");
                return true;
            }

            if (Suffix(Rv, "iamos"))
            {
                Ct = RemoveSuffix(Ct, "iamos");
                return true;
            }

            if (Suffix(Rv, "armos"))
            {
                Ct = RemoveSuffix(Ct, "armos");
                return true;
            }

            if (Suffix(Rv, "ermos"))
            {
                Ct = RemoveSuffix(Ct, "ermos");
                return true;
            }

            if (Suffix(Rv, "areis"))
            {
                Ct = RemoveSuffix(Ct, "areis");
                return true;
            }

            if (Suffix(Rv, "ereis"))
            {
                Ct = RemoveSuffix(Ct, "ereis");
                return true;
            }

            if (Suffix(Rv, "ireis"))
            {
                Ct = RemoveSuffix(Ct, "ireis");
                return true;
            }

            if (Suffix(Rv, "asses"))
            {
                Ct = RemoveSuffix(Ct, "asses");
                return true;
            }

            if (Suffix(Rv, "esses"))
            {
                Ct = RemoveSuffix(Ct, "esses");
                return true;
            }

            if (Suffix(Rv, "isses"))
            {
                Ct = RemoveSuffix(Ct, "isses");
                return true;
            }

            if (Suffix(Rv, "astes"))
            {
                Ct = RemoveSuffix(Ct, "astes");
                return true;
            }

            if (Suffix(Rv, "assem"))
            {
                Ct = RemoveSuffix(Ct, "assem");
                return true;
            }

            if (Suffix(Rv, "essem"))
            {
                Ct = RemoveSuffix(Ct, "essem");
                return true;
            }

            if (Suffix(Rv, "issem"))
            {
                Ct = RemoveSuffix(Ct, "issem");
                return true;
            }

            if (Suffix(Rv, "ardes"))
            {
                Ct = RemoveSuffix(Ct, "ardes");
                return true;
            }

            if (Suffix(Rv, "erdes"))
            {
                Ct = RemoveSuffix(Ct, "erdes");
                return true;
            }

            if (Suffix(Rv, "irdes"))
            {
                Ct = RemoveSuffix(Ct, "irdes");
                return true;
            }

            if (Suffix(Rv, "ariam"))
            {
                Ct = RemoveSuffix(Ct, "ariam");
                return true;
            }

            if (Suffix(Rv, "eriam"))
            {
                Ct = RemoveSuffix(Ct, "eriam");
                return true;
            }

            if (Suffix(Rv, "iriam"))
            {
                Ct = RemoveSuffix(Ct, "iriam");
                return true;
            }

            if (Suffix(Rv, "arias"))
            {
                Ct = RemoveSuffix(Ct, "arias");
                return true;
            }

            if (Suffix(Rv, "erias"))
            {
                Ct = RemoveSuffix(Ct, "erias");
                return true;
            }

            if (Suffix(Rv, "irias"))
            {
                Ct = RemoveSuffix(Ct, "irias");
                return true;
            }

            if (Suffix(Rv, "estes"))
            {
                Ct = RemoveSuffix(Ct, "estes");
                return true;
            }

            if (Suffix(Rv, "istes"))
            {
                Ct = RemoveSuffix(Ct, "istes");
                return true;
            }

            if (Suffix(Rv, "areis"))
            {
                Ct = RemoveSuffix(Ct, "areis");
                return true;
            }

            if (Suffix(Rv, "aveis"))
            {
                Ct = RemoveSuffix(Ct, "aveis");
                return true;
            }
        }

        // suffix length = 4
        if (Rv.Length >= 4)
        {
            if (Suffix(Rv, "aria"))
            {
                Ct = RemoveSuffix(Ct, "aria");
                return true;
            }

            if (Suffix(Rv, "eria"))
            {
                Ct = RemoveSuffix(Ct, "eria");
                return true;
            }

            if (Suffix(Rv, "iria"))
            {
                Ct = RemoveSuffix(Ct, "iria");
                return true;
            }

            if (Suffix(Rv, "asse"))
            {
                Ct = RemoveSuffix(Ct, "asse");
                return true;
            }

            if (Suffix(Rv, "esse"))
            {
                Ct = RemoveSuffix(Ct, "esse");
                return true;
            }

            if (Suffix(Rv, "isse"))
            {
                Ct = RemoveSuffix(Ct, "isse");
                return true;
            }

            if (Suffix(Rv, "aste"))
            {
                Ct = RemoveSuffix(Ct, "aste");
                return true;
            }

            if (Suffix(Rv, "este"))
            {
                Ct = RemoveSuffix(Ct, "este");
                return true;
            }

            if (Suffix(Rv, "iste"))
            {
                Ct = RemoveSuffix(Ct, "iste");
                return true;
            }

            if (Suffix(Rv, "arei"))
            {
                Ct = RemoveSuffix(Ct, "arei");
                return true;
            }

            if (Suffix(Rv, "erei"))
            {
                Ct = RemoveSuffix(Ct, "erei");
                return true;
            }

            if (Suffix(Rv, "irei"))
            {
                Ct = RemoveSuffix(Ct, "irei");
                return true;
            }

            if (Suffix(Rv, "aram"))
            {
                Ct = RemoveSuffix(Ct, "aram");
                return true;
            }

            if (Suffix(Rv, "eram"))
            {
                Ct = RemoveSuffix(Ct, "eram");
                return true;
            }

            if (Suffix(Rv, "iram"))
            {
                Ct = RemoveSuffix(Ct, "iram");
                return true;
            }

            if (Suffix(Rv, "avam"))
            {
                Ct = RemoveSuffix(Ct, "avam");
                return true;
            }

            if (Suffix(Rv, "arem"))
            {
                Ct = RemoveSuffix(Ct, "arem");
                return true;
            }

            if (Suffix(Rv, "erem"))
            {
                Ct = RemoveSuffix(Ct, "erem");
                return true;
            }

            if (Suffix(Rv, "irem"))
            {
                Ct = RemoveSuffix(Ct, "irem");
                return true;
            }

            if (Suffix(Rv, "ando"))
            {
                Ct = RemoveSuffix(Ct, "ando");
                return true;
            }

            if (Suffix(Rv, "endo"))
            {
                Ct = RemoveSuffix(Ct, "endo");
                return true;
            }

            if (Suffix(Rv, "indo"))
            {
                Ct = RemoveSuffix(Ct, "indo");
                return true;
            }

            if (Suffix(Rv, "arao"))
            {
                Ct = RemoveSuffix(Ct, "arao");
                return true;
            }

            if (Suffix(Rv, "erao"))
            {
                Ct = RemoveSuffix(Ct, "erao");
                return true;
            }

            if (Suffix(Rv, "irao"))
            {
                Ct = RemoveSuffix(Ct, "irao");
                return true;
            }

            if (Suffix(Rv, "adas"))
            {
                Ct = RemoveSuffix(Ct, "adas");
                return true;
            }

            if (Suffix(Rv, "idas"))
            {
                Ct = RemoveSuffix(Ct, "idas");
                return true;
            }

            if (Suffix(Rv, "aras"))
            {
                Ct = RemoveSuffix(Ct, "aras");
                return true;
            }

            if (Suffix(Rv, "eras"))
            {
                Ct = RemoveSuffix(Ct, "eras");
                return true;
            }

            if (Suffix(Rv, "iras"))
            {
                Ct = RemoveSuffix(Ct, "iras");
                return true;
            }

            if (Suffix(Rv, "avas"))
            {
                Ct = RemoveSuffix(Ct, "avas");
                return true;
            }

            if (Suffix(Rv, "ares"))
            {
                Ct = RemoveSuffix(Ct, "ares");
                return true;
            }

            if (Suffix(Rv, "eres"))
            {
                Ct = RemoveSuffix(Ct, "eres");
                return true;
            }

            if (Suffix(Rv, "ires"))
            {
                Ct = RemoveSuffix(Ct, "ires");
                return true;
            }

            if (Suffix(Rv, "ados"))
            {
                Ct = RemoveSuffix(Ct, "ados");
                return true;
            }

            if (Suffix(Rv, "idos"))
            {
                Ct = RemoveSuffix(Ct, "idos");
                return true;
            }

            if (Suffix(Rv, "amos"))
            {
                Ct = RemoveSuffix(Ct, "amos");
                return true;
            }

            if (Suffix(Rv, "emos"))
            {
                Ct = RemoveSuffix(Ct, "emos");
                return true;
            }

            if (Suffix(Rv, "imos"))
            {
                Ct = RemoveSuffix(Ct, "imos");
                return true;
            }

            if (Suffix(Rv, "iras"))
            {
                Ct = RemoveSuffix(Ct, "iras");
                return true;
            }

            if (Suffix(Rv, "ieis"))
            {
                Ct = RemoveSuffix(Ct, "ieis");
                return true;
            }
        }

        // suffix length = 3
        if (Rv.Length >= 3)
        {
            if (Suffix(Rv, "ada"))
            {
                Ct = RemoveSuffix(Ct, "ada");
                return true;
            }

            if (Suffix(Rv, "ida"))
            {
                Ct = RemoveSuffix(Ct, "ida");
                return true;
            }

            if (Suffix(Rv, "ara"))
            {
                Ct = RemoveSuffix(Ct, "ara");
                return true;
            }

            if (Suffix(Rv, "era"))
            {
                Ct = RemoveSuffix(Ct, "era");
                return true;
            }

            if (Suffix(Rv, "ira"))
            {
                Ct = RemoveSuffix(Ct, "ava");
                return true;
            }

            if (Suffix(Rv, "iam"))
            {
                Ct = RemoveSuffix(Ct, "iam");
                return true;
            }

            if (Suffix(Rv, "ado"))
            {
                Ct = RemoveSuffix(Ct, "ado");
                return true;
            }

            if (Suffix(Rv, "ido"))
            {
                Ct = RemoveSuffix(Ct, "ido");
                return true;
            }

            if (Suffix(Rv, "ias"))
            {
                Ct = RemoveSuffix(Ct, "ias");
                return true;
            }

            if (Suffix(Rv, "ais"))
            {
                Ct = RemoveSuffix(Ct, "ais");
                return true;
            }

            if (Suffix(Rv, "eis"))
            {
                Ct = RemoveSuffix(Ct, "eis");
                return true;
            }

            if (Suffix(Rv, "ira"))
            {
                Ct = RemoveSuffix(Ct, "ira");
                return true;
            }

            if (Suffix(Rv, "ear"))
            {
                Ct = RemoveSuffix(Ct, "ear");
                return true;
            }
        }

        // suffix length = 2
        if (Rv.Length >= 2)
        {
            if (Suffix(Rv, "ia"))
            {
                Ct = RemoveSuffix(Ct, "ia");
                return true;
            }

            if (Suffix(Rv, "ei"))
            {
                Ct = RemoveSuffix(Ct, "ei");
                return true;
            }

            if (Suffix(Rv, "am"))
            {
                Ct = RemoveSuffix(Ct, "am");
                return true;
            }

            if (Suffix(Rv, "em"))
            {
                Ct = RemoveSuffix(Ct, "em");
                return true;
            }

            if (Suffix(Rv, "ar"))
            {
                Ct = RemoveSuffix(Ct, "ar");
                return true;
            }

            if (Suffix(Rv, "er"))
            {
                Ct = RemoveSuffix(Ct, "er");
                return true;
            }

            if (Suffix(Rv, "ir"))
            {
                Ct = RemoveSuffix(Ct, "ir");
                return true;
            }

            if (Suffix(Rv, "as"))
            {
                Ct = RemoveSuffix(Ct, "as");
                return true;
            }

            if (Suffix(Rv, "es"))
            {
                Ct = RemoveSuffix(Ct, "es");
                return true;
            }

            if (Suffix(Rv, "is"))
            {
                Ct = RemoveSuffix(Ct, "is");
                return true;
            }

            if (Suffix(Rv, "eu"))
            {
                Ct = RemoveSuffix(Ct, "eu");
                return true;
            }

            if (Suffix(Rv, "iu"))
            {
                Ct = RemoveSuffix(Ct, "iu");
                return true;
            }

            if (Suffix(Rv, "iu"))
            {
                Ct = RemoveSuffix(Ct, "iu");
                return true;
            }

            if (Suffix(Rv, "ou"))
            {
                Ct = RemoveSuffix(Ct, "ou");
                return true;
            }
        }

        // no ending was removed by step2
        return false;
    }

    /// <summary>
    /// Delete suffix 'i' if in RV and preceded by 'c'
    /// </summary>
    private void Step3()
    {
        if (Rv == null)
            return;
        if (Suffix(Rv, "i") && SuffixPreceded(Rv, "i", "c"))
        {
            Ct = RemoveSuffix(Ct, "i");
        }
    }

    /// <summary>
    /// <para>
    /// Residual suffix
    /// </para>
    /// <para>
    /// If the word ends with one of the suffixes (os a i o á í ó) in RV, delete it
    /// </para>
    /// </summary>
    private void Step4()
    {
        if (Rv == null)
            return;
        if (Suffix(Rv, "os"))
        {
            Ct = RemoveSuffix(Ct, "os");
            return;
        }

        if (Suffix(Rv, "a"))
        {
            Ct = RemoveSuffix(Ct, "a");
            return;
        }

        if (Suffix(Rv, "i"))
        {
            Ct = RemoveSuffix(Ct, "i");
            return;
        }

        if (Suffix(Rv, "o"))
        {
            Ct = RemoveSuffix(Ct, "o");
            return;
        }
    }

    /// <summary>
    /// <para>
    /// If the word ends with one of ( e é ê) in RV,delete it, and if preceded by 'gu' (or 'ci') with
    /// the 'u' (or 'i') in RV, delete the 'u' (or 'i')
    /// </para>
    /// <para>
    /// Or if the word ends ç remove the cedilha
    /// </para>
    /// </summary>
    private void Step5()
    {
        if (Rv == null)
            return;
        if (Suffix(Rv, "e"))
        {
            if (SuffixPreceded(Rv, "e", "gu"))
            {
                Ct = RemoveSuffix(Ct, "e");
                Ct = RemoveSuffix(Ct, "u");
                return;
            }

            if (SuffixPreceded(Rv, "e", "ci"))
            {
                Ct = RemoveSuffix(Ct, "e");
                Ct = RemoveSuffix(Ct, "i");
                return;
            }

            Ct = RemoveSuffix(Ct, "e");
            return;
        }
    }

    /// <summary>
    /// For log and debug purpose
    /// </summary>
    /// <returns>TERM, CT, RV, R1 and R2</returns>
    internal virtual string Log()
    {
        return " (TERM = " + TermName + ")" + " (CT = " + Ct + ")" + " (RV = " + Rv + ")" + " (R1 = " + R1 + ")" + " (R2 = " + R2 + ")";
    }
}

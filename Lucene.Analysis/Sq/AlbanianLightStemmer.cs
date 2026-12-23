using System;
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Sq;

/// <summary>
/// Light stemmer for Albanian.
/// </summary>
public class AlbanianLightStemmer
{
    private static readonly int MINIMUM_STEM_LENGTH = 3;

    private static readonly string[] INFLECTIONS =
    {
        // class 1 admirative imperfect plural (punuakëshim)
        "uakeshim",
        "uakeshin",
        "uakeshit",
        // passive imperfect plural of class 1 verbs (punoheshim); admirative imperfect singular
        "oheshim",
        "oheshin",
        "oheshit",
        "uakesha",
        "uakeshe",
        // optative plural; passive imperfect singular; passive imperative plural (punohuni);
        // admirative 2nd singular (punuakësh)
        "ofshim",
        "ofshin",
        "ofshit",
        "ohesha",
        "oheshe",
        "ohuni",
        "uakesh",
        // class 1 admirative plural (punuakemi); Gheg imperfect plural (punojshim)
        "uakemi",
        "uakeni",
        "ojshim",
        "ojshit",
        "ojshin",
        // optative singular; Gheg imperfect singular (punojsha); -uaj verbs 1st/3rd plural
        // (shkruajmë); passive present plural; -je nouns plural dative; class 2 passive
        // imperfect plural; admirative; -enj plural
        "ofsha",
        "ofshe",
        "ofshi",
        "ojsha",
        "ojshe",
        "uajme",
        "uajne",
        "ohemi",
        "oheni",
        "jeve",
        "uani",
        "uakam",
        "uakan",
        "enjve",
        "enjsh",
        "eshim",
        "eshin",
        "eshit",
        "ohesh",
        // plurals in -inj (arabaxhinj), -llarë (baballarë), -ëra (baltëra) and -ajë nouns
        // with their plural endings
        "injve",
        "injsh",
        "erave",
        "erash",
        "llare",
        "jave",
        "jash",
        // class 1 imperfect and 1st/3rd plural present; -ej verbs 1st/3rd plural (kthejmë);
        // optative base; passive present; class 2 passive imperfect; -je nouns plural ablative
        "onim",
        "onin",
        "onit",
        "onte",
        "ojme",
        "ojne",
        "ejme",
        "ejne",
        "shim",
        "shin",
        "shit",
        "ofte",
        "ofsh",
        "ohem",
        "ohet",
        "ohen",
        "ohej",
        "esha",
        "eshe",
        "jesh",
        // plural dative/ablative; accusative of -i nouns (shtëpinë); plural in -ëra; -ej verbs
        // aorist (ktheva) and participle (kthyer); -je nouns; -uaj verbs; class 1 aorist,
        // participle, imperfect, 2nd plural, subjunctive, optative; class 2 imperfect plural;
        // optative; participle
        "injt",
        "llar",
        "erat",
        "uaka",
        "uake",
        "enjt",
        "eve",
        "ave",
        "ive",
        "ine",
        "esh",
        "ash",
        "ish",
        "era",
        "eva",
        "yer",
        "jes",
        "jet",
        "jen",
        "jat",
        "inj",
        "enj",
        "uaj",
        "uam",
        "uat",
        "uan",
        "uar",
        "ova",
        "ove",
        "oje",
        "oja",
        "oni",
        "osh",
        "ohu",
        "nim",
        "nin",
        "nit",
        "oft",
        "sha",
        "she",
        "shi",
        // definite singular and plural, accusative, genitive/dative, plural dative;
        // class 1 present and aorist (incl. the -ov- aorist stem); participle; -je nouns;
        // passive; 2nd plural -ni and 2nd singular subjunctive -sh of consonant stems;
        // palatal plurals' definite -të; Gheg genitive -s (shpis)
        "et",
        "it",
        "ut",
        "at",
        "in",
        "un",
        "en",
        "es",
        "ve",
        "on",
        "oj",
        "oi",
        "ov",
        "ur",
        "je",
        "ja",
        "em",
        "ej",
        "se",
        "te",
        "sh",
        "ni",
        "t",
        "s",
        // indefinite plural, definite nominative, feminine, imperative of class 1 (puno)
        "i",
        "u",
        "a",
        "e",
        "o",
    };

    private static readonly string[] DERIVATIONS =
    {
        // "shm" is what is left of the feminine "-shme" once the inflection step has
        // taken its final vowel. "-ist" (artist, komunist) also covers the feminine "-iste"
        // and the imperfect of the -is verbs (arratiste), once "-e" is gone.
        "shme", "shem", "isht", "shm", "ues", "tar", "tor", "ist", "im", "je",
    };

    public virtual int Stem(char[] s, int len)
    {
        if (len < 3) // do not touch
        {
            return len;
        }

        // Normalizing can expose another ending (mësonjëtore → mësonj → mëson → mës), so the
        // whole thing repeats until nothing changes; that also makes the stemmer idempotent.
        int before;
        do
        {
            before = len;
            if (len >= 4) // three-letter words carry no removable ending, but "miq" still normalizes
            {
                int unstripped;
                do
                {
                    unstripped = len;
                    len = RemoveInflections(s, len);
                    len = RemoveLongest(s, len, DERIVATIONS, false);
                }
                while (len < unstripped);
            }
            len = Normalize(s, len);
        }
        while (len < before);

        return len;
    }

    private static int RemoveInflections(char[] s, int len)
    {
        int before;
        do
        {
            before = len;
            len = RemoveLongest(s, len, INFLECTIONS, true);
        }
        while (len < before);
        return len;
    }

    private static int RemoveLongest(char[] s, int len, string[] suffixes, bool inflection)
    {
        foreach (string suffix in suffixes)
        {
            if (len - suffix.Length >= MINIMUM_STEM_LENGTH
                && EndsWith(s, len, suffix)
                && (inflection ? IsInflection(s, len, suffix) : IsDerivation(s, len, suffix)))
            {
                return len - suffix.Length;
            }
        }
        return len;
    }

    private static bool IsDerivation(char[] s, int len, string suffix)
    {
        return !suffix.Equals("tor", StringComparison.Ordinal) || s[len - 4] == 'e';
    }

    private static bool IsInflection(char[] s, int len, string suffix)
    {
        int stemLen = len - suffix.Length;
        char before = s[stemLen - 1];

        switch (suffix)
        {
            case "et":
                if (IsConsonantCluster(s, stemLen))
                {
                    return false;
                }
                return !(len >= 8 && EndsWith(s, len, "itet")) || EndsWith(s, len, "itetet");
            case "at":
            case "it":
                return !IsConsonantCluster(s, stemLen);
            case "ve":
                return !IsVowel(before);
            case "se":
                return before == 'i';
            case "s":
                return before == 'i' && len >= 5;
            case "ive":
                return before != 't' && !(before == 's' && s[stemLen - 2] != 'e');
            case "nim":
            case "nin":
            case "nit":
            case "ni":
                return !IsVowel(before);
            case "sh":
            case "sha":
            case "she":
            case "shi":
            case "shim":
            case "shin":
            case "shit":
                return !IsVowel(before) && before != 'f';
            case "ut":
                return before == 'k' || before == 'g' || before == 'h' || IsVowel(before);
            case "em":
                return !EndsWith(s, len, "izem");
            case "te":
            case "t":
                return before == 'q' || EndsWith(s, stemLen, "gj") || EndsWith(s, stemLen, "uj");
            case "enj":
            case "enjt":
            case "enjve":
            case "enjsh":
                return !(before == 'r' && s[stemLen - 2] != 'r');
            default:
                return true;
        }
    }

    private static int Normalize(char[] s, int len)
    {
        // -ëm first, so that the -ër it may uncover (i afërm → afër) is syncopated too
        if (len >= 4 && s[len - 1] == 'm' && DropsFinalM(s[len - 2]))
        {
            len--;
        }

        if (len >= 4
            && (EndsWith(s, len, "er") || EndsWith(s, len, "el"))
            && TakesSyncope(s[len - 3]))
        {
            s[len - 2] = s[len - 1];
            len--;
        }
        else if (len >= 5 && EndsWith(s, len, "err") && TakesSyncope(s[len - 4]))
        {
            s[len - 3] = 'r';
            len--;
        }

        if (len >= 6 && EndsWith(s, len, "izem"))
        {
            s[len - 2] = 'm';
            len--;
        }

        if (len >= 4 && (EndsWith(s, len, "gj") || EndsWith(s, len, "nj")))
        {
            len--;
        }
        else if (len >= 3 && s[len - 1] == 'q' && !IsConsonantCluster(s, len))
        {
            s[len - 1] = 'k';
        }
        else if (len >= 5 && EndsWith(s, len, "ull"))
        {
            s[len - 3] = 'u';
            s[len - 2] = 'j';
            len--;
        }

        return len;
    }

    private static bool TakesSyncope(char c)
    {
        switch (c)
        {
            case 'b':
            case 'd':
            case 'f':
            case 'g':
            case 'h':
            case 'j':
            case 'k':
            case 'm':
            case 'p':
            case 't':
            case 'v':
                return true;
            default:
                return false;
        }
    }

    private static bool DropsFinalM(char c)
    {
        switch (c)
        {
            case 'b':
            case 'd':
            case 'g':
            case 'k':
            case 'l':
            case 'n':
            case 'p':
            case 'r':
            case 's':
            case 't':
                return true;
            default:
                return false;
        }
    }

    private static bool IsConsonantCluster(char[] s, int len)
    {
        if (len != 3)
        {
            return false;
        }
        if (IsDigraph(s[0], s[1]))
        {
            return !IsVowel(s[2]);
        }
        return s[1] == 'g' && s[2] == 'j' && !IsVowel(s[0]);
    }

    private static bool IsDigraph(char a, char b)
    {
        switch (b)
        {
            case 'h':
                return a == 'd' || a == 's' || a == 't' || a == 'x' || a == 'z';
            case 'j':
                return a == 'g' || a == 'n';
            case 'l':
                return a == 'l';
            case 'r':
                return a == 'r';
            default:
                return false;
        }
    }

    private static bool IsVowel(char c)
    {
        switch (c)
        {
            case 'a':
            case 'e':
            case 'i':
            case 'o':
            case 'u':
            case 'y':
                return true;
            default:
                return false;
        }
    }
}

using Lucene.Analysis;
using Lucene.Analysis.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.En;
internal class KStemmer
{
    private static readonly int MaxWordLen = 50;
    private static readonly string[] exceptionWords = new[]
    {
        "aide",
        "bathe",
        "caste",
        "cute",
        "dame",
        "dime",
        "doge",
        "done",
        "dune",
        "envelope",
        "gage",
        "grille",
        "grippe",
        "lobe",
        "mane",
        "mare",
        "nape",
        "node",
        "pane",
        "pate",
        "plane",
        "pope",
        "programme",
        "quite",
        "ripe",
        "rote",
        "rune",
        "sage",
        "severe",
        "shoppe",
        "sine",
        "slime",
        "snipe",
        "steppe",
        "suite",
        "swinge",
        "tare",
        "tine",
        "tope",
        "tripe",
        "twine"
    };
    private static readonly string[][] directConflations = new[]
    {
        new[]
        {
            "aging",
            "age"
        },
        new[]
        {
            "going",
            "go"
        },
        new[]
        {
            "goes",
            "go"
        },
        new[]
        {
            "lying",
            "lie"
        },
        new[]
        {
            "using",
            "use"
        },
        new[]
        {
            "owing",
            "owe"
        },
        new[]
        {
            "suing",
            "sue"
        },
        new[]
        {
            "dying",
            "die"
        },
        new[]
        {
            "tying",
            "tie"
        },
        new[]
        {
            "vying",
            "vie"
        },
        new[]
        {
            "aged",
            "age"
        },
        new[]
        {
            "used",
            "use"
        },
        new[]
        {
            "vied",
            "vie"
        },
        new[]
        {
            "cued",
            "cue"
        },
        new[]
        {
            "died",
            "die"
        },
        new[]
        {
            "eyed",
            "eye"
        },
        new[]
        {
            "hued",
            "hue"
        },
        new[]
        {
            "iced",
            "ice"
        },
        new[]
        {
            "lied",
            "lie"
        },
        new[]
        {
            "owed",
            "owe"
        },
        new[]
        {
            "sued",
            "sue"
        },
        new[]
        {
            "toed",
            "toe"
        },
        new[]
        {
            "tied",
            "tie"
        },
        new[]
        {
            "does",
            "do"
        },
        new[]
        {
            "doing",
            "do"
        },
        new[]
        {
            "aeronautical",
            "aeronautics"
        },
        new[]
        {
            "mathematical",
            "mathematics"
        },
        new[]
        {
            "political",
            "politics"
        },
        new[]
        {
            "metaphysical",
            "metaphysics"
        },
        new[]
        {
            "cylindrical",
            "cylinder"
        },
        new[]
        {
            "nazism",
            "nazi"
        },
        new[]
        {
            "ambiguity",
            "ambiguous"
        },
        new[]
        {
            "barbarity",
            "barbarous"
        },
        new[]
        {
            "credulity",
            "credulous"
        },
        new[]
        {
            "generosity",
            "generous"
        },
        new[]
        {
            "spontaneity",
            "spontaneous"
        },
        new[]
        {
            "unanimity",
            "unanimous"
        },
        new[]
        {
            "voracity",
            "voracious"
        },
        new[]
        {
            "fled",
            "flee"
        },
        new[]
        {
            "miscarriage",
            "miscarry"
        }
    };
    private static readonly string[][] countryNationality = new[]
    {
        new[]
        {
            "afghan",
            "afghanistan"
        },
        new[]
        {
            "african",
            "africa"
        },
        new[]
        {
            "albanian",
            "albania"
        },
        new[]
        {
            "algerian",
            "algeria"
        },
        new[]
        {
            "american",
            "america"
        },
        new[]
        {
            "andorran",
            "andorra"
        },
        new[]
        {
            "angolan",
            "angola"
        },
        new[]
        {
            "arabian",
            "arabia"
        },
        new[]
        {
            "argentine",
            "argentina"
        },
        new[]
        {
            "armenian",
            "armenia"
        },
        new[]
        {
            "asian",
            "asia"
        },
        new[]
        {
            "australian",
            "australia"
        },
        new[]
        {
            "austrian",
            "austria"
        },
        new[]
        {
            "azerbaijani",
            "azerbaijan"
        },
        new[]
        {
            "azeri",
            "azerbaijan"
        },
        new[]
        {
            "bangladeshi",
            "bangladesh"
        },
        new[]
        {
            "belgian",
            "belgium"
        },
        new[]
        {
            "bermudan",
            "bermuda"
        },
        new[]
        {
            "bolivian",
            "bolivia"
        },
        new[]
        {
            "bosnian",
            "bosnia"
        },
        new[]
        {
            "botswanan",
            "botswana"
        },
        new[]
        {
            "brazilian",
            "brazil"
        },
        new[]
        {
            "british",
            "britain"
        },
        new[]
        {
            "bulgarian",
            "bulgaria"
        },
        new[]
        {
            "burmese",
            "burma"
        },
        new[]
        {
            "californian",
            "california"
        },
        new[]
        {
            "cambodian",
            "cambodia"
        },
        new[]
        {
            "canadian",
            "canada"
        },
        new[]
        {
            "chadian",
            "chad"
        },
        new[]
        {
            "chilean",
            "chile"
        },
        new[]
        {
            "chinese",
            "china"
        },
        new[]
        {
            "colombian",
            "colombia"
        },
        new[]
        {
            "croat",
            "croatia"
        },
        new[]
        {
            "croatian",
            "croatia"
        },
        new[]
        {
            "cuban",
            "cuba"
        },
        new[]
        {
            "cypriot",
            "cyprus"
        },
        new[]
        {
            "czechoslovakian",
            "czechoslovakia"
        },
        new[]
        {
            "danish",
            "denmark"
        },
        new[]
        {
            "egyptian",
            "egypt"
        },
        new[]
        {
            "equadorian",
            "equador"
        },
        new[]
        {
            "eritrean",
            "eritrea"
        },
        new[]
        {
            "estonian",
            "estonia"
        },
        new[]
        {
            "ethiopian",
            "ethiopia"
        },
        new[]
        {
            "european",
            "europe"
        },
        new[]
        {
            "fijian",
            "fiji"
        },
        new[]
        {
            "filipino",
            "philippines"
        },
        new[]
        {
            "finnish",
            "finland"
        },
        new[]
        {
            "french",
            "france"
        },
        new[]
        {
            "gambian",
            "gambia"
        },
        new[]
        {
            "georgian",
            "georgia"
        },
        new[]
        {
            "german",
            "germany"
        },
        new[]
        {
            "ghanian",
            "ghana"
        },
        new[]
        {
            "greek",
            "greece"
        },
        new[]
        {
            "grenadan",
            "grenada"
        },
        new[]
        {
            "guamian",
            "guam"
        },
        new[]
        {
            "guatemalan",
            "guatemala"
        },
        new[]
        {
            "guinean",
            "guinea"
        },
        new[]
        {
            "guyanan",
            "guyana"
        },
        new[]
        {
            "haitian",
            "haiti"
        },
        new[]
        {
            "hawaiian",
            "hawaii"
        },
        new[]
        {
            "holland",
            "dutch"
        },
        new[]
        {
            "honduran",
            "honduras"
        },
        new[]
        {
            "hungarian",
            "hungary"
        },
        new[]
        {
            "icelandic",
            "iceland"
        },
        new[]
        {
            "indonesian",
            "indonesia"
        },
        new[]
        {
            "iranian",
            "iran"
        },
        new[]
        {
            "iraqi",
            "iraq"
        },
        new[]
        {
            "iraqui",
            "iraq"
        },
        new[]
        {
            "irish",
            "ireland"
        },
        new[]
        {
            "israeli",
            "israel"
        },
        new[]
        {
            "italian",
            "italy"
        },
        new[]
        {
            "jamaican",
            "jamaica"
        },
        new[]
        {
            "japanese",
            "japan"
        },
        new[]
        {
            "jordanian",
            "jordan"
        },
        new[]
        {
            "kampuchean",
            "cambodia"
        },
        new[]
        {
            "kenyan",
            "kenya"
        },
        new[]
        {
            "korean",
            "korea"
        },
        new[]
        {
            "kuwaiti",
            "kuwait"
        },
        new[]
        {
            "lankan",
            "lanka"
        },
        new[]
        {
            "laotian",
            "laos"
        },
        new[]
        {
            "latvian",
            "latvia"
        },
        new[]
        {
            "lebanese",
            "lebanon"
        },
        new[]
        {
            "liberian",
            "liberia"
        },
        new[]
        {
            "libyan",
            "libya"
        },
        new[]
        {
            "lithuanian",
            "lithuania"
        },
        new[]
        {
            "macedonian",
            "macedonia"
        },
        new[]
        {
            "madagascan",
            "madagascar"
        },
        new[]
        {
            "malaysian",
            "malaysia"
        },
        new[]
        {
            "maltese",
            "malta"
        },
        new[]
        {
            "mauritanian",
            "mauritania"
        },
        new[]
        {
            "mexican",
            "mexico"
        },
        new[]
        {
            "micronesian",
            "micronesia"
        },
        new[]
        {
            "moldovan",
            "moldova"
        },
        new[]
        {
            "monacan",
            "monaco"
        },
        new[]
        {
            "mongolian",
            "mongolia"
        },
        new[]
        {
            "montenegran",
            "montenegro"
        },
        new[]
        {
            "moroccan",
            "morocco"
        },
        new[]
        {
            "myanmar",
            "burma"
        },
        new[]
        {
            "namibian",
            "namibia"
        },
        new[]
        {
            "nepalese",
            "nepal"
        },
        new[]
        {
            "nicaraguan",
            "nicaragua"
        },
        new[]
        {
            "nigerian",
            "nigeria"
        },
        new[]
        {
            "norwegian",
            "norway"
        },
        new[]
        {
            "omani",
            "oman"
        },
        new[]
        {
            "pakistani",
            "pakistan"
        },
        new[]
        {
            "panamanian",
            "panama"
        },
        new[]
        {
            "papuan",
            "papua"
        },
        new[]
        {
            "paraguayan",
            "paraguay"
        },
        new[]
        {
            "peruvian",
            "peru"
        },
        new[]
        {
            "portuguese",
            "portugal"
        },
        new[]
        {
            "romanian",
            "romania"
        },
        new[]
        {
            "rumania",
            "romania"
        },
        new[]
        {
            "rumanian",
            "romania"
        },
        new[]
        {
            "russian",
            "russia"
        },
        new[]
        {
            "rwandan",
            "rwanda"
        },
        new[]
        {
            "samoan",
            "samoa"
        },
        new[]
        {
            "scottish",
            "scotland"
        },
        new[]
        {
            "serb",
            "serbia"
        },
        new[]
        {
            "serbian",
            "serbia"
        },
        new[]
        {
            "siam",
            "thailand"
        },
        new[]
        {
            "siamese",
            "thailand"
        },
        new[]
        {
            "slovakia",
            "slovak"
        },
        new[]
        {
            "slovakian",
            "slovak"
        },
        new[]
        {
            "slovenian",
            "slovenia"
        },
        new[]
        {
            "somali",
            "somalia"
        },
        new[]
        {
            "somalian",
            "somalia"
        },
        new[]
        {
            "spanish",
            "spain"
        },
        new[]
        {
            "swedish",
            "sweden"
        },
        new[]
        {
            "swiss",
            "switzerland"
        },
        new[]
        {
            "syrian",
            "syria"
        },
        new[]
        {
            "taiwanese",
            "taiwan"
        },
        new[]
        {
            "tanzanian",
            "tanzania"
        },
        new[]
        {
            "texan",
            "texas"
        },
        new[]
        {
            "thai",
            "thailand"
        },
        new[]
        {
            "tunisian",
            "tunisia"
        },
        new[]
        {
            "turkish",
            "turkey"
        },
        new[]
        {
            "ugandan",
            "uganda"
        },
        new[]
        {
            "ukrainian",
            "ukraine"
        },
        new[]
        {
            "uruguayan",
            "uruguay"
        },
        new[]
        {
            "uzbek",
            "uzbekistan"
        },
        new[]
        {
            "venezuelan",
            "venezuela"
        },
        new[]
        {
            "vietnamese",
            "viet"
        },
        new[]
        {
            "virginian",
            "virginia"
        },
        new[]
        {
            "yemeni",
            "yemen"
        },
        new[]
        {
            "yugoslav",
            "yugoslavia"
        },
        new[]
        {
            "yugoslavian",
            "yugoslavia"
        },
        new[]
        {
            "zambian",
            "zambia"
        },
        new[]
        {
            "zealander",
            "zealand"
        },
        new[]
        {
            "zimbabwean",
            "zimbabwe"
        }
    };
    private static readonly string[] supplementDict = new[]
    {
        "aids",
        "applicator",
        "capacitor",
        "digitize",
        "electromagnet",
        "ellipsoid",
        "exosphere",
        "extensible",
        "ferromagnet",
        "graphics",
        "hydromagnet",
        "polygraph",
        "toroid",
        "superconduct",
        "backscatter",
        "connectionism"
    };
    private static readonly string[] properNouns = new[]
    {
        "abrams",
        "achilles",
        "acropolis",
        "adams",
        "agnes",
        "aires",
        "alexander",
        "alexis",
        "alfred",
        "algiers",
        "alps",
        "amadeus",
        "ames",
        "amos",
        "andes",
        "angeles",
        "annapolis",
        "antilles",
        "aquarius",
        "archimedes",
        "arkansas",
        "asher",
        "ashly",
        "athens",
        "atkins",
        "atlantis",
        "avis",
        "bahamas",
        "bangor",
        "barbados",
        "barger",
        "bering",
        "brahms",
        "brandeis",
        "brussels",
        "bruxelles",
        "cairns",
        "camoros",
        "camus",
        "carlos",
        "celts",
        "chalker",
        "charles",
        "cheops",
        "ching",
        "christmas",
        "cocos",
        "collins",
        "columbus",
        "confucius",
        "conners",
        "connolly",
        "copernicus",
        "cramer",
        "cyclops",
        "cygnus",
        "cyprus",
        "dallas",
        "damascus",
        "daniels",
        "davies",
        "davis",
        "decker",
        "denning",
        "dennis",
        "descartes",
        "dickens",
        "doris",
        "douglas",
        "downs",
        "dreyfus",
        "dukakis",
        "dulles",
        "dumfries",
        "ecclesiastes",
        "edwards",
        "emily",
        "erasmus",
        "euphrates",
        "evans",
        "everglades",
        "fairbanks",
        "federales",
        "fisher",
        "fitzsimmons",
        "fleming",
        "forbes",
        "fowler",
        "france",
        "francis",
        "goering",
        "goodling",
        "goths",
        "grenadines",
        "guiness",
        "hades",
        "harding",
        "harris",
        "hastings",
        "hawkes",
        "hawking",
        "hayes",
        "heights",
        "hercules",
        "himalayas",
        "hippocrates",
        "hobbs",
        "holmes",
        "honduras",
        "hopkins",
        "hughes",
        "humphreys",
        "illinois",
        "indianapolis",
        "inverness",
        "iris",
        "iroquois",
        "irving",
        "isaacs",
        "italy",
        "james",
        "jarvis",
        "jeffreys",
        "jesus",
        "jones",
        "josephus",
        "judas",
        "julius",
        "kansas",
        "keynes",
        "kipling",
        "kiwanis",
        "lansing",
        "laos",
        "leeds",
        "levis",
        "leviticus",
        "lewis",
        "louis",
        "maccabees",
        "madras",
        "maimonides",
        "maldive",
        "massachusetts",
        "matthews",
        "mauritius",
        "memphis",
        "mercedes",
        "midas",
        "mingus",
        "minneapolis",
        "mohammed",
        "moines",
        "morris",
        "moses",
        "myers",
        "myknos",
        "nablus",
        "nanjing",
        "nantes",
        "naples",
        "neal",
        "netherlands",
        "nevis",
        "nostradamus",
        "oedipus",
        "olympus",
        "orleans",
        "orly",
        "papas",
        "paris",
        "parker",
        "pauling",
        "peking",
        "pershing",
        "peter",
        "peters",
        "philippines",
        "phineas",
        "pisces",
        "pryor",
        "pythagoras",
        "queens",
        "rabelais",
        "ramses",
        "reynolds",
        "rhesus",
        "rhodes",
        "richards",
        "robins",
        "rodgers",
        "rogers",
        "rubens",
        "sagittarius",
        "seychelles",
        "socrates",
        "texas",
        "thames",
        "thomas",
        "tiberias",
        "tunis",
        "venus",
        "vilnius",
        "wales",
        "warner",
        "wilkins",
        "williams",
        "wyoming",
        "xmas",
        "yonkers",
        "zeus",
        "frances",
        "aarhus",
        "adonis",
        "andrews",
        "angus",
        "antares",
        "aquinas",
        "arcturus",
        "ares",
        "artemis",
        "augustus",
        "ayers",
        "barnabas",
        "barnes",
        "becker",
        "bejing",
        "biggs",
        "billings",
        "boeing",
        "boris",
        "borroughs",
        "briggs",
        "buenos",
        "calais",
        "caracas",
        "cassius",
        "cerberus",
        "ceres",
        "cervantes",
        "chantilly",
        "chartres",
        "chester",
        "connally",
        "conner",
        "coors",
        "cummings",
        "curtis",
        "daedalus",
        "dionysus",
        "dobbs",
        "dolores",
        "edmonds"
    };
    internal class DictEntry
    {
        internal bool exception;
        internal string root;
        internal DictEntry(string root, bool isException)
        {
            this.root = root;
            this.exception = isException;
        }
    }

    private static readonly CharArrayMap<DictEntry> dict_ht = InitializeDictHash();
    private readonly OpenStringBuilder word = new OpenStringBuilder();
    private int j;
    /* index of final letter in stem (within word) */
    private int k;
    private char PenultChar()
    {
        return word.CharAt(k - 1);
    }

    private bool IsVowel(int index)
    {
        return !IsCons(index);
    }

    private bool IsCons(int index)
    {
        char ch;
        ch = word.CharAt(index);
        if ((ch == 'a') || (ch == 'e') || (ch == 'i') || (ch == 'o') || (ch == 'u'))
            return false;
        if ((ch != 'y') || (index == 0))
            return true;
        else
            return (!IsCons(index - 1));
    }

    private static CharArrayMap<DictEntry> InitializeDictHash()
    {
        DictEntry defaultEntry;
        DictEntry entry;
        CharArrayMap<DictEntry> d = new CharArrayMap(1000, false);
        for (int i = 0; i < exceptionWords.Length; i++)
        {
            if (!d.ContainsKey(exceptionWords[i]))
            {
                entry = new DictEntry(exceptionWords[i], true);
                d.Put(exceptionWords[i], entry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + exceptionWords[i] + "] already in dictionary 1");
            }
        }

        for (int i = 0; i < directConflations.Length; i++)
        {
            if (!d.ContainsKey(directConflations[i][0]))
            {
                entry = new DictEntry(directConflations[i][1], false);
                d.Put(directConflations[i][0], entry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + directConflations[i][0] + "] already in dictionary 2");
            }
        }

        for (int i = 0; i < countryNationality.Length; i++)
        {
            if (!d.ContainsKey(countryNationality[i][0]))
            {
                entry = new DictEntry(countryNationality[i][1], false);
                d.Put(countryNationality[i][0], entry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + countryNationality[i][0] + "] already in dictionary 3");
            }
        }

        defaultEntry = new DictEntry(null, false);
        string[] array;
        array = KStemData1.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData2.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData3.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData4.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData5.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData6.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        array = KStemData7.data;
        for (int i = 0; i < array.Length; i++)
        {
            if (!d.ContainsKey(array[i]))
            {
                d.Put(array[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + array[i] + "] already in dictionary 4");
            }
        }

        for (int i = 0; i < KStemData8.data.Length; i++)
        {
            if (!d.ContainsKey(KStemData8.data[i]))
            {
                d.Put(KStemData8.data[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + KStemData8.data[i] + "] already in dictionary 4");
            }
        }

        for (int i = 0; i < supplementDict.Length; i++)
        {
            if (!d.ContainsKey(supplementDict[i]))
            {
                d.Put(supplementDict[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + supplementDict[i] + "] already in dictionary 5");
            }
        }

        for (int i = 0; i < properNouns.Length; i++)
        {
            if (!d.ContainsKey(properNouns[i]))
            {
                d.Put(properNouns[i], defaultEntry);
            }
            else
            {
                throw new Exception("Warning: Entry [" + properNouns[i] + "] already in dictionary 6");
            }
        }

        return d;
    }

    private bool IsAlpha(char ch)
    {
        // terms must be lowercased already
        return ch >= 'a' && ch <= 'z';
    }

    /* length of stem within word */
    private int StemLength()
    {
        return j + 1;
    }

    private bool EndsIn(char[] s)
    {
        if (s.Length > k)
            return false;
        int r = word.Length() - s.Length;
        /* length of word before this suffix */
        j = k;
        for (int r1 = r, i = 0; i < s.Length; i++, r1++)
        {
            if (s[i] != word.CharAt(r1))
                return false;
        }

        j = r - 1;
        /* index of the character BEFORE the posfix */
        return true;
    }

    private bool EndsIn(char a, char b)
    {
        if (2 > k)
            return false;
        // check left to right since the endings have often already matched
        if (word.CharAt(k - 1) == a && word.CharAt(k) == b)
        {
            j = k - 2;
            return true;
        }

        return false;
    }

    private bool EndsIn(char a, char b, char c)
    {
        if (3 > k)
            return false;
        if (word.CharAt(k - 2) == a && word.CharAt(k - 1) == b && word.CharAt(k) == c)
        {
            j = k - 3;
            return true;
        }

        return false;
    }

    private bool EndsIn(char a, char b, char c, char d)
    {
        if (4 > k)
            return false;
        if (word.CharAt(k - 3) == a && word.CharAt(k - 2) == b && word.CharAt(k - 1) == c && word.CharAt(k) == d)
        {
            j = k - 4;
            return true;
        }

        return false;
    }

    private DictEntry WordInDict()
    {
        /// <summary>
        /// if (matchedEntry != null) { if (dict_ht.get(word.getArray(), 0,
        /// word.size()) != matchedEntry) {
        /// System.out.println("Uh oh... cached entry doesn't match"); } return
        /// matchedEntry; }
        /// *
        /// </summary>
        if (matchedEntry != null)
            return matchedEntry;
        DictEntry e = dict_ht.Get(word.GetArray(), 0, word.Length());
        if (e != null && !e.exception)
        {
            // only cache if it's not an exception.
            matchedEntry = e;
        }

        // lookups.add(word.toString());
        return e;
    }

    /* Convert plurals to singular form, and '-ies' to 'y' */
    private void Plural()
    {
        if (word.CharAt(k) == 's')
        {
            if (EndsIn('i', 'e', 's'))
            {
                word.SetLength(j + 3);
                k--;
                if (Lookup())
                    /* ensure calories -> calorie */
                    return;
                k++;
                word.UnsafeWrite('s');
                SetSuffix("y");
                Lookup();
            }
            else if (EndsIn('e', 's'))
            {
                /* try just removing the "s" */
                word.SetLength(j + 2);
                k--;
                /*
                 * note: don't check for exceptions here. So, `aides' -> `aide', but
                 * `aided' -> `aid'. The exception for double s is used to prevent
                 * crosses -> crosse. This is actually correct if crosses is a plural
                 * noun (a type of racket used in lacrosse), but the verb is much more
                 * common
                 */
                /// <summary>
                /// *
                /// YCS: this was the one place where lookup was not followed by return.
                /// So restructure it. if ((j>0)& &(lookup(word.toString())) & &
                /// !((word.charAt(j) == 's') & & (word.charAt(j-1) == 's'))) return;
                /// ***
                /// </summary>
                bool tryE = j > 0 && !((word.CharAt(j) == 's') && (word.CharAt(j - 1) == 's'));
                if (tryE && Lookup())
                    return;
                word.SetLength(j + 1);
                k--;
                if (Lookup())
                    return;
                /* the default is to retain the "e" */
                word.UnsafeWrite('e');
                k++;
                // if we didn't try the "e" ending before
                if (!tryE)
                    Lookup();
                return;
            }
            else
            {
                if (word.Length() > 3 && PenultChar() != 's' && !EndsIn('o', 'u', 's'))
                {
                    word.SetLength(k);
                    k--;
                    Lookup();
                }
            }
        }
    }

    private void SetSuffix(string s)
    {
        SetSuff(s, s.Length());
    }

    /* replace old suffix with s */
    private void SetSuff(string s, int len)
    {
        word.SetLength(j + 1);
        for (int l = 0; l < len; l++)
        {
            word.UnsafeWrite(s.CharAt(l));
        }

        k = j + len;
    }

    /* Returns true if the word is found in the dictionary */
    // almost all uses of lookup() return immediately and are
    // followed by another lookup in the dict. Store the match
    // to avoid this double lookup.
    internal DictEntry matchedEntry = null;
    private bool Lookup()
    {
        matchedEntry = dict_ht.Get(word.GetArray(), 0, word.Count);
        return matchedEntry != null;
    }

    // Set<String> lookups = new HashSet<>();
    /* convert past tense (-ed) to present, and `-ied' to `y' */
    private void PastTense()
    {
        /*
         * Handle words less than 5 letters with a direct mapping This prevents
         * (fled -> fl).
         */
        if (word.Length() <= 4)
            return;
        if (EndsIn('i', 'e', 'd'))
        {
            word.SetLength(j + 3);
            k--;
            if (Lookup())
                /* we almost always want to convert -ied to -y, but */
                return;
            /* this isn't true for short words (died->die) */
            k++;
            /* I don't know any long words that this applies to, */
            word.UnsafeWrite('d');
            /* but just in case... */
            SetSuffix("y");
            Lookup();
            return;
        }

        /* the vowelInStem() is necessary so we don't stem acronyms */
        if (EndsIn('e', 'd') && VowelInStem())
        {
            /* see if the root ends in `e' */
            word.SetLength(j + 2);
            k = j + 1;
            DictEntry entry = WordInDict();
            if (entry != null)
                if (!entry.exception)
                    /*
                     * if it's in the dictionary and
                     * not an exception
                     */
                    return;
            /* try removing the "ed" */
            word.SetLength(j + 1);
            k = j;
            if (Lookup())
                return;
            if (DoubleC(k))
            {
                word.SetLength(k);
                k--;
                if (Lookup())
                    return;
                word.UnsafeWrite(word.CharAt(k));
                k++;
                Lookup();
                return;
            }

            if ((word.CharAt(0) == 'u') && (word.CharAt(1) == 'n'))
            {
                word.UnsafeWrite('e');
                word.UnsafeWrite('d');
                k = k + 2;
                // nolookup()
                return;
            }

            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            k = j + 1;
            // nolookup() - we already tried the "e" ending
            return;
        }
    }

    /* return TRUE if word ends with a double consonant */
    private bool DoubleC(int i)
    {
        if (i < 1)
            return false;
        if (word.CharAt(i) != word.CharAt(i - 1))
            return false;
        return (IsCons(i));
    }

    private bool VowelInStem()
    {
        for (int i = 0; i < StemLength(); i++)
        {
            if (IsVowel(i))
                return true;
        }

        return false;
    }

    /* handle `-ing' endings */
    private void Aspect()
    {
        if (word.Length() <= 5)
            return;
        /* the vowelinstem() is necessary so we don't stem acronyms */
        if (EndsIn('i', 'n', 'g') && VowelInStem())
        {
            /* try adding an `e' to the stem and check against the dictionary */
            word.SetCharAt(j + 1, 'e');
            word.SetLength(j + 2);
            k = j + 1;
            DictEntry entry = WordInDict();
            if (entry != null)
            {
                if (!entry.exception)
                    /* if it's in the dictionary and not an exception */
                    return;
            }

            /* adding on the `e' didn't work, so remove it */
            word.SetLength(k);
            k--;
            if (Lookup())
                return;
            /* if I can remove a doubled consonant and get a word, then do so */
            if (DoubleC(k))
            {
                k--;
                word.SetLength(k + 1);
                if (Lookup())
                    return;
                word.UnsafeWrite(word.CharAt(k));
                /* restore the doubled consonant */
                /* the default is to leave the consonant doubled */
                /* (e.g.,`fingerspelling' -> `fingerspell'). Unfortunately */
                /* `bookselling' -> `booksell' and `mislabelling' -> `mislabell'). */
                /* Without making the algorithm significantly more complicated, this */
                /* is the best I can do */
                k++;
                Lookup();
                return;
            }

            if ((j > 0) && IsCons(j) && IsCons(j - 1))
            {
                k = j;
                word.SetLength(k + 1);
                // nolookup() because we already did according to the comment
                return;
            }

            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            k = j + 1;
            // nolookup(); we already tried an 'e' ending
            return;
        }
    }

    /*
     * this routine deals with -ity endings. It accepts -ability, -ibility, and
     * -ality, even without checking the dictionary because they are so
     * productive. The first two are mapped to -ble, and the -ity is remove for
     * the latter
     */
    private void ItyEndings()
    {
        int old_k = k;
        if (EndsIn('i', 't', 'y'))
        {
            word.SetLength(j + 1);
            /* try just removing -ity */
            k = j;
            if (Lookup())
                return;
            word.UnsafeWrite('e');
            /* try removing -ity and adding -e */
            k = j + 1;
            if (Lookup())
                return;
            word.SetCharAt(j + 1, 'i');
            word.Append("ty");
            k = old_k;
            /*
             * the -ability and -ibility endings are highly productive, so just accept
             * them
             */
            if ((j > 0) && (word.CharAt(j - 1) == 'i') && (word.CharAt(j) == 'l'))
            {
                word.SetLength(j - 1);
                word.Append("le");
                /* convert to -ble */
                k = j;
                Lookup();
                return;
            }

            /* ditto for -ivity */
            if ((j > 0) && (word.CharAt(j - 1) == 'i') && (word.CharAt(j) == 'v'))
            {
                word.SetLength(j + 1);
                word.UnsafeWrite('e');
                /* convert to -ive */
                k = j + 1;
                Lookup();
                return;
            }

            /* ditto for -ality */
            if ((j > 0) && (word.CharAt(j - 1) == 'a') && (word.CharAt(j) == 'l'))
            {
                word.SetLength(j + 1);
                k = j;
                Lookup();
                return;
            }

            if (Lookup())
                return;
            /* the default is to remove -ity altogether */
            word.SetLength(j + 1);
            k = j;
            // nolookup(), we already did it.
            return;
        }
    }

    /* handle -ence and -ance */
    private void NceEndings()
    {
        int old_k = k;
        char word_char;
        if (EndsIn('n', 'c', 'e'))
        {
            word_char = word.CharAt(j);
            if (!((word_char == 'e') || (word_char == 'a')))
                return;
            word.SetLength(j);
            word.UnsafeWrite('e');
            /* try converting -e/ance to -e (adherance/adhere) */
            k = j;
            if (Lookup())
                return;
            word.SetLength(j);
            /*
             * try removing -e/ance altogether
             * (disappearance/disappear)
             */
            k = j - 1;
            if (Lookup())
                return;
            word.UnsafeWrite(word_char);
            /* restore the original ending */
            word.Append("nce");
            k = old_k; // nolookup() because we restored the original ending
        }

        return;
    }

    /* handle -ness */
    private void NessEndings()
    {
        if (EndsIn('n', 'e', 's', 's'))
        {
            /*
             * this is a very productive endings, so
             * just accept it
             */
            word.SetLength(j + 1);
            k = j;
            if (word.CharAt(j) == 'i')
                word.SetCharAt(j, 'y');
            Lookup();
        }

        return;
    }

    /* handle -ism */
    private void IsmEndings()
    {
        if (EndsIn('i', 's', 'm'))
        {
            /*
             * this is a very productive ending, so just
             * accept it
             */
            word.SetLength(j + 1);
            k = j;
            Lookup();
        }

        return;
    }

    /* this routine deals with -ment endings. */
    private void MentEndings()
    {
        int old_k = k;
        if (EndsIn('m', 'e', 'n', 't'))
        {
            word.SetLength(j + 1);
            k = j;
            if (Lookup())
                return;
            word.Append("ment");
            k = old_k; // nolookup
        }

        return;
    }

    /* this routine deals with -ize endings. */
    private void IzeEndings()
    {
        int old_k = k;
        if (EndsIn('i', 'z', 'e'))
        {
            word.SetLength(j + 1);
            /* try removing -ize entirely */
            k = j;
            if (Lookup())
                return;
            word.UnsafeWrite('i');
            if (DoubleC(j))
            {
                /* allow for a doubled consonant */
                word.SetLength(j);
                k = j - 1;
                if (Lookup())
                    return;
                word.UnsafeWrite(word.CharAt(j - 1));
            }

            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            /* try removing -ize and adding -e */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            word.Append("ize");
            k = old_k; // nolookup()
        }

        return;
    }

    /* handle -ency and -ancy */
    private void NcyEndings()
    {
        if (EndsIn('n', 'c', 'y'))
        {
            if (!((word.CharAt(j) == 'e') || (word.CharAt(j) == 'a')))
                return;
            word.SetCharAt(j + 2, 't');
            /* try converting -ncy to -nt */
            word.SetLength(j + 3);
            k = j + 2;
            if (Lookup())
                return;
            word.SetCharAt(j + 2, 'c');
            /* the default is to convert it to -nce */
            word.UnsafeWrite('e');
            k = j + 3;
            Lookup();
        }

        return;
    }

    /* handle -able and -ible */
    private void BleEndings()
    {
        int old_k = k;
        char word_char;
        if (EndsIn('b', 'l', 'e'))
        {
            if (!((word.CharAt(j) == 'a') || (word.CharAt(j) == 'i')))
                return;
            word_char = word.CharAt(j);
            word.SetLength(j);
            /* try just removing the ending */
            k = j - 1;
            if (Lookup())
                return;
            if (DoubleC(k))
            {
                /* allow for a doubled consonant */
                word.SetLength(k);
                k--;
                if (Lookup())
                    return;
                k++;
                word.UnsafeWrite(word.CharAt(k - 1));
            }

            word.SetLength(j);
            word.UnsafeWrite('e');
            /* try removing -a/ible and adding -e */
            k = j;
            if (Lookup())
                return;
            word.SetLength(j);
            word.Append("ate");
            /* try removing -able and adding -ate */
            /* (e.g., compensable/compensate) */
            k = j + 2;
            if (Lookup())
                return;
            word.SetLength(j);
            word.UnsafeWrite(word_char);
            /* restore the original values */
            word.Append("ble");
            k = old_k; // nolookup()
        }

        return;
    }

    /*
     * handle -ic endings. This is fairly straightforward, but this is also the
     * only place we try *expanding* an ending, -ic -> -ical. This is to handle
     * cases like `canonic' -> `canonical'
     */
    private void IcEndings()
    {
        if (EndsIn('i', 'c'))
        {
            word.SetLength(j + 3);
            word.Append("al");
            /* try converting -ic to -ical */
            k = j + 4;
            if (Lookup())
                return;
            word.SetCharAt(j + 1, 'y');
            /* try converting -ic to -y */
            word.SetLength(j + 2);
            k = j + 1;
            if (Lookup())
                return;
            word.SetCharAt(j + 1, 'e');
            /* try converting -ic to -e */
            if (Lookup())
                return;
            word.SetLength(j + 1);
            /* try removing -ic altogether */
            k = j;
            if (Lookup())
                return;
            word.Append("ic");
            /* restore the original ending */
            k = j + 2; // nolookup()
        }

        return;
    }

    private static char[] ization = "ization".ToCharArray();
    private static char[] ition = "ition".ToCharArray();
    private static char[] ation = "ation".ToCharArray();
    private static char[] ication = "ication".ToCharArray();
    /* handle some derivational endings */
    /*
   * this routine deals with -ion, -ition, -ation, -ization, and -ication. The
   * -ization ending is always converted to -ize
   */
    private void IonEndings()
    {
        int old_k = k;
        if (!EndsIn('i', 'o', 'n'))
        {
            return;
        }

        if (EndsIn(ization))
        {
            /*
             * the -ize ending is very productive, so simply
             * accept it as the root
             */
            word.SetLength(j + 3);
            word.UnsafeWrite('e');
            k = j + 3;
            Lookup();
            return;
        }

        if (EndsIn(ition))
        {
            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            k = j + 1;
            if (Lookup())
                /*
                 * remove -ition and add `e', and check against the
                 * dictionary
                 */
                return;
            /* (e.g., definition->define, opposition->oppose) */
            /* restore original values */
            word.SetLength(j + 1);
            word.Append("ition");
            k = old_k; // nolookup()
        }
        else if (EndsIn(ation))
        {
            word.SetLength(j + 3);
            word.UnsafeWrite('e');
            k = j + 3;
            if (Lookup())
                /* remove -ion and add `e', and check against the dictionary */
                return;
            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            /*
             * remove -ation and add `e', and check against the
             * dictionary
             */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            /*
             * just remove -ation (resignation->resign) and
             * check dictionary
             */
            k = j;
            if (Lookup())
                return;
            /* restore original values */
            word.SetLength(j + 1);
            word.Append("ation");
            k = old_k; // nolookup()
        }

        if (EndsIn(ication))
        {
            word.SetLength(j + 1);
            word.UnsafeWrite('y');
            k = j + 1;
            if (Lookup())
                /*
                 * remove -ication and add `y', and check against the
                 * dictionary
                 */
                return;
            /* (e.g., amplification -> amplify) */
            /* restore original values */
            word.SetLength(j + 1);
            word.Append("ication");
            k = old_k; // nolookup()
        }

        // if (endsIn(ion)) {
        if (true)
        {
            // we checked for this earlier... just need to set "j"
            // YCS
            j = k - 3;
            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            k = j + 1;
            if (Lookup())
                /* remove -ion and add `e', and check against the dictionary */
                return;
            word.SetLength(j + 1);
            k = j;
            if (Lookup())
                /* remove -ion, and if it's found, treat that as the root */
                return;
            /* restore original values */
            word.SetLength(j + 1);
            word.Append("ion");
            k = old_k; // nolookup()
        }

        // nolookup(); all of the other paths restored original values
        return;
    }

    /*
     * this routine deals with -er, -or, -ier, and -eer. The -izer ending is
     * always converted to -ize
     */
    private void ErAndOrEndings()
    {
        int old_k = k;
        // YCS
        if (word.CharAt(k) != 'r')
            return;
        char word_char;
        if (EndsIn('i', 'z', 'e', 'r'))
        {
            /*
             * -ize is very productive, so accept it
             * as the root
             */
            word.SetLength(j + 4);
            k = j + 3;
            Lookup();
            return;
        }

        if (EndsIn('e', 'r') || EndsIn('o', 'r'))
        {
            word_char = word.CharAt(j + 1);
            if (DoubleC(j))
            {
                word.SetLength(j);
                k = j - 1;
                if (Lookup())
                    return;
                word.UnsafeWrite(word.CharAt(j - 1)); /* restore the doubled consonant */
            }

            if (word.CharAt(j) == 'i')
            {
                /* do we have a -ier ending? */
                word.SetCharAt(j, 'y');
                word.SetLength(j + 1);
                k = j;
                if (Lookup())
                    /* yes, so check against the dictionary */
                    return;
                word.SetCharAt(j, 'i');
                /* restore the endings */
                word.UnsafeWrite('e');
            }

            if (word.CharAt(j) == 'e')
            {
                /* handle -eer */
                word.SetLength(j);
                k = j - 1;
                if (Lookup())
                    return;
                word.UnsafeWrite('e');
            }

            word.SetLength(j + 2);
            /* remove the -r ending */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            /* try removing -er/-or */
            k = j;
            if (Lookup())
                return;
            word.UnsafeWrite('e');
            /* try removing -or and adding -e */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            word.UnsafeWrite(word_char);
            word.UnsafeWrite('r');
            /* restore the word to the way it was */
            k = old_k; // nolookup()
        }
    }

    /*
     * this routine deals with -ly endings. The -ally ending is always converted
     * to -al Sometimes this will temporarily leave us with a non-word (e.g.,
     * heuristically maps to heuristical), but then the -al is removed in the next
     * step.
     */
    private void LyEndings()
    {
        int old_k = k;
        if (EndsIn('l', 'y'))
        {
            word.SetCharAt(j + 2, 'e');
            if (Lookup())
                return;
            word.SetCharAt(j + 2, 'y');
            word.SetLength(j + 1);
            /* try just removing the -ly */
            k = j;
            if (Lookup())
                return;
            if ((j > 0) && (word.CharAt(j - 1) == 'a') && (word.CharAt(j) == 'l'))
                /*
                 * always
                 * convert
                 * -
                 * ally
                 * to
                 * -
                 * al
                 */
                return;
            word.Append("ly");
            k = old_k;
            if ((j > 0) && (word.CharAt(j - 1) == 'a') && (word.CharAt(j) == 'b'))
            {
                /*
                 * always
                 * convert
                 * -
                 * ably
                 * to
                 * -
                 * able
                 */
                word.SetCharAt(j + 2, 'e');
                k = j + 2;
                return;
            }

            if (word.CharAt(j) == 'i')
            {
                /* e.g., militarily -> military */
                word.SetLength(j);
                word.UnsafeWrite('y');
                k = j;
                if (Lookup())
                    return;
                word.SetLength(j);
                word.Append("ily");
                k = old_k;
            }

            word.SetLength(j + 1);
            k = j; // nolookup()... we already tried removing the "ly" variant
        }

        return;
    }

    /*
     * this routine deals with -al endings. Some of the endings from the previous
     * routine are finished up here.
     */
    private void AlEndings()
    {
        int old_k = k;
        if (word.Length() < 4)
            return;
        if (EndsIn('a', 'l'))
        {
            word.SetLength(j + 1);
            k = j;
            if (Lookup())
                /* try just removing the -al */
                return;
            if (DoubleC(j))
            {
                /* allow for a doubled consonant */
                word.SetLength(j);
                k = j - 1;
                if (Lookup())
                    return;
                word.UnsafeWrite(word.CharAt(j - 1));
            }

            word.SetLength(j + 1);
            word.UnsafeWrite('e');
            /* try removing the -al and adding -e */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            word.Append("um");
            /* try converting -al to -um */
            /* (e.g., optimal - > optimum ) */
            k = j + 2;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            word.Append("al");
            /* restore the ending to the way it was */
            k = old_k;
            if ((j > 0) && (word.CharAt(j - 1) == 'i') && (word.CharAt(j) == 'c'))
            {
                word.SetLength(j - 1);
                /* try removing -ical */
                k = j - 2;
                if (Lookup())
                    return;
                word.SetLength(j - 1);
                word.UnsafeWrite('y');
                /* try turning -ical to -y (e.g., bibliographical) */
                k = j - 1;
                if (Lookup())
                    return;
                word.SetLength(j - 1);
                word.Append("ic");
                /* the default is to convert -ical to -ic */
                k = j;
                // nolookup() ... converting ical to ic means removing "al" which we
                // already tried
                // ERROR
                Lookup();
                return;
            }

            if (word.CharAt(j) == 'i')
            {
                /* sometimes -ial endings should be removed */
                word.SetLength(j);
                /* (sometimes it gets turned into -y, but we */
                k = j - 1;
                /* aren't dealing with that case for now) */
                if (Lookup())
                    return;
                word.Append("ial");
                k = old_k;
                Lookup();
            }
        }

        return;
    }

    /*
     * this routine deals with -ive endings. It normalizes some of the -ative
     * endings directly, and also maps some -ive endings to -ion.
     */
    private void IveEndings()
    {
        int old_k = k;
        if (EndsIn('i', 'v', 'e'))
        {
            word.SetLength(j + 1);
            /* try removing -ive entirely */
            k = j;
            if (Lookup())
                return;
            word.UnsafeWrite('e');
            /* try removing -ive and adding -e */
            k = j + 1;
            if (Lookup())
                return;
            word.SetLength(j + 1);
            word.Append("ive");
            if ((j > 0) && (word.CharAt(j - 1) == 'a') && (word.CharAt(j) == 't'))
            {
                word.SetCharAt(j - 1, 'e');
                /* try removing -ative and adding -e */
                word.SetLength(j);
                /* (e.g., determinative -> determine) */
                k = j - 1;
                if (Lookup())
                    return;
                word.SetLength(j - 1);
                /* try just removing -ative */
                if (Lookup())
                    return;
                word.Append("ative");
                k = old_k;
            }

            /* try mapping -ive to -ion (e.g., injunctive/injunction) */
            word.SetCharAt(j + 2, 'o');
            word.SetCharAt(j + 3, 'n');
            if (Lookup())
                return;
            word.SetCharAt(j + 2, 'v');
            /* restore the original values */
            word.SetCharAt(j + 3, 'e');
            k = old_k; // nolookup()
        }

        return;
    }

    internal KStemmer()
    {
    }

    internal virtual string Stem(string term)
    {
        bool changed = Stem(term.ToCharArray(), term.Length());
        if (!changed)
            return term;
        return AsString();
    }

    /// <summary>
    /// Returns the result of the stem (assuming the word was changed) as a String.
    /// </summary>
    internal virtual string AsString()
    {
        string s = GetString();
        if (s != null)
            return s;
        return word.ToString();
    }

    internal virtual CharSequence AsCharSequence()
    {
        return result != null ? result : word;
    }

    internal virtual string GetString()
    {
        return result;
    }

    internal virtual char[] GetChars()
    {
        return word.GetArray();
    }

    internal virtual int GetLength()
    {
        return word.Length();
    }

    internal string result;
    private bool Matched()
    {
        /// <summary>
        /// if (!lookups.contains(word.toString())) { throw new
        /// RuntimeException("didn't look up "+word.toString()+" prev="+prevLookup);
        /// }
        /// *
        /// </summary>
         // lookup();
        return matchedEntry != null;
    }

    /// <summary>
    /// Stems the text in the token. Returns true if changed.
    /// </summary>
    internal virtual bool Stem(char[] term, int len)
    {
        result = null;
        k = len - 1;
        if ((k <= 1) || (k >= MaxWordLen - 1))
        {
            // don't stem
            return false;
        }

        // first check the stemmer dictionaries, and avoid using the
        // cache if it's in there.
        DictEntry entry = dict_ht.Get(term, 0, len);
        if (entry != null)
        {
            if (entry.root != null)
            {
                result = entry.root;
                return true;
            }

            return false;
        }

        word.Reset();
        // allocate enough space so that an expansion is never needed
        word.Reserve(len + 10);
        for (int i = 0; i < len; i++)
        {
            char ch = term[i];
            // don't stem
            if (!IsAlpha(ch))
                return false;
            // don't lowercase... it's a requirement that lowercase filter be
            // used before this stemmer.
            word.UnsafeWrite(ch);
        }

        matchedEntry = null;
        /// <summary>
        /// lookups.clear(); lookups.add(word.toString());
        /// *
        /// </summary>
         /*
         * This while loop will never be executed more than one time; it is here
         * only to allow the break statement to be used to escape as soon as a word
         * is recognized
         */
        while (true)
        {
            // YCS: extra lookup()s were inserted so we don't need to
            // do an extra wordInDict() here.
            Plural();
            if (Matched())
                break;
            PastTense();
            if (Matched())
                break;
            Aspect();
            if (Matched())
                break;
            ItyEndings();
            if (Matched())
                break;
            NessEndings();
            if (Matched())
                break;
            IonEndings();
            if (Matched())
                break;
            ErAndOrEndings();
            if (Matched())
                break;
            LyEndings();
            if (Matched())
                break;
            AlEndings();
            if (Matched())
                break;
            entry = WordInDict();
            IveEndings();
            if (Matched())
                break;
            IzeEndings();
            if (Matched())
                break;
            MentEndings();
            if (Matched())
                break;
            BleEndings();
            if (Matched())
                break;
            IsmEndings();
            if (Matched())
                break;
            IcEndings();
            if (Matched())
                break;
            NcyEndings();
            if (Matched())
                break;
            NceEndings();
            Matched();
            break;
        }

        /*
         * try for a direct mapping (allows for cases like `Italian'->`Italy' and
         * `Italians'->`Italy')
         */
        entry = matchedEntry;
        if (entry != null)
        {
            // may be null, which means that "word" is the stem
            result = entry.root;
        }

        /// <summary>
        /// caching off is normally faster if (cache != null & & cache.size() <
        ///maxCacheSize ) { char [ ] key  =  new  char [ len ] ; System.arraycopy ( term , 0 , ///key , 0 , len ) ; if ( result !  =  null ) { cache.put ( key , result ) ; } else { ///cache.put ( key , word.toString ( ) ) ; } } ///*
        /// </summary>
        /// <summary>
        /// if (entry == null) { if (!word.toString().equals(new String(term,0,len)))
        /// { System.out.println("CASE:" + word.toString() + "," + new
        /// String(term,0,len));
        /// 
        /// } }
        /// *
        /// </summary>
         // no entry matched means result is "word"
        return true;
    }
}
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.Sq;

/// <summary>
/// Tests for <see cref="AlbanianLightStemFilter"/>.
/// </summary>
public class TestAlbanianLightStemFilter : BaseTokenStreamTestCase
{
    private Analyzer analyzer;

    public override void SetUp()
    {
        base.SetUp();
        analyzer = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(source, new AlbanianLightStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    private void Check(string stem, params string[] forms)
    {
        foreach (string form in forms)
        {
            CheckOneTerm(analyzer, form, stem);
        }
    }

    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("sqlighttestdata.zip"), "sqlight.txt");
    }

    public virtual void TestMasculineNouns()
    {
        Check("mal", "mal", "mali", "malin", "malit", "male", "malet", "maleve", "malesh");
        Check("det", "det", "deti", "detin", "detit", "dete", "detet", "deteve", "detesh");
        Check("vend", "vend", "vendi", "vendin", "vendit", "vende", "vendet", "vendeve", "vendesh");
        // "u" type (stem ends in h, k, g or a stressed vowel)
        Check("allah", "allah", "allahu", "allahun", "allahut");
        Check("zot", "zot", "zoti", "zotit", "zotin");
        // nouns in -im
        Check(
            "bes",
            "besim",
            "besimi",
            "besimin",
            "besimit",
            "besime",
            "besimet",
            "besimeve",
            "besimesh");
    }

    public virtual void TestFeminineNouns()
    {
        Check("vajz", "vajze", "vajza", "vajzen", "vajzes", "vajzat", "vajzave", "vajzash");
        Check("pun", "pune", "puna", "punen", "punes", "punet", "puneve", "punesh");
        Check("gjuh", "gjuhe", "gjuha", "gjuhen", "gjuhes", "gjuhet", "gjuheve", "gjuhesh");
        Check(
            "shkoll",
            "shkolle",
            "shkolla",
            "shkollen",
            "shkolles",
            "shkollat",
            "shkollave",
            "shkollash");
        Check("rrug", "rruge", "rruga", "rrugen", "rruges", "rruget", "rrugeve");
        Check("dit", "dite", "dita", "diten", "dites", "ditet", "diteve", "ditesh");
        Check("lul", "lule", "lulja", "lulen", "lules", "lulet", "luleve", "lulesh");
        // -i nouns: the stacked endings all conflate
        Check("shtep", "shtepi", "shtepia", "shtepine", "shtepise", "shtepite", "shtepive", "shtepish");
        Check("lir", "liri", "liria", "lirine", "lirise", "lirite", "lirive", "lirish");
        Check("shoqer", "shoqeri", "shoqeria", "shoqerine", "shoqerise", "shoqerite", "shoqerive");
        // -je nouns
        Check("lut", "lutje", "lutja", "lutjen", "lutjes", "lutjet", "lutjeve", "lutjesh");
        Check("fem", "femije", "femija", "femijen", "femijes", "femijet", "femijeve", "femijesh");
    }

    public virtual void TestSyncope()
    {
        Check("libr", "liber", "libri", "librin", "librit", "libra", "librat", "librave", "librash");
        Check("emr", "emer", "emri", "emrin", "emrit", "emra", "emrat", "emrave");
        Check("zemr", "zemer", "zemra", "zemren", "zemres", "zemrat", "zemrave");
        Check("qendr", "qender", "qendra", "qendren", "qendres", "qendrat");
        Check("motr", "moter", "motra", "motren", "motres", "motrat");
        Check("dimr", "dimer", "dimri", "dimrin", "dimrit");
        Check("numr", "numer", "numri", "numrin", "numrat");
        Check("vjetr", "vjeter", "vjetra", "vjetrit", "vjetrat");
        Check("teatr", "teater", "teatri", "teatrin", "teatrit");
        Check("ministr", "minister", "ministri", "ministrin", "ministrat");
        Check("ajr", "ajer", "ajri", "ajrin", "ajrit");
        Check("afr", "afer", "aferm", "aferme", "afermit");
        Check("cakrr", "cakerr", "cakrri", "cakrrin");
        Check("arkl", "arkel", "arkli", "arklin", "arkla");
        Check("vegjl", "vegjel", "vegjlit", "vegjla");
        // roots in -er after z, r, l, n, s are left alone
        Check("sheqer", "sheqer", "sheqeri", "sheqerin");
        Check("vellazer", "vellazeri", "vellazerim", "vellazerimi");
    }

    public virtual void TestOtherPlurals()
    {
        Check("arabaxh", "arabaxhi", "arabaxhinj", "arabaxhinjt", "arabaxhinjve", "arabaxhinjsh");
        Check("bab", "baba", "babai", "baballare", "baballaret", "baballareve");
        Check("balt", "balte", "balta", "balten", "baltera", "balterat", "balterave");
        Check("zon", "zonje", "zonja", "zonjen", "zonjes", "zonjat", "zonjave");
        Check("gjun", "gjunje", "gjunjet");
        // -enj plural (lumë / lumenj)
        Check("lum", "lume", "lumi", "lumin", "lumenj", "lumenjte", "lumenjve", "lumenjsh");
    }

    public virtual void TestTorLoanwords()
    {
        Check("histor", "histori", "historia", "historine", "historise");
        Check("historik", "historik", "historike", "historiket");
        Check("sektor", "sektor", "sektori", "sektorin", "sektoret");
        Check("motor", "motor", "motori", "motoret");
        Check("doktor", "doktor", "doktori", "doktoret");
        Check("pun", "punetor", "punetore", "punetoret");
        Check("luft", "luftetor", "luftetoret", "lufta", "luften");
    }

    public virtual void TestIdempotent()
    {
        foreach (string word in
            new string[]
            {
                "mesonjetoret",
                "afermit",
                "siperme",
                "lumenjve",
                "arbunjve",
                "medhenj",
                "biznesmeneve",
                "nepermjet",
                "popujve",
                "miqte"
            })
        {
            string once = Stem(word);
            CheckOneTerm(analyzer, once, once);
        }
    }

    private static string Stem(string word)
    {
        char[] buffer = word.ToCharArray();
        int len = new AlbanianLightStemmer().Stem(buffer, buffer.Length);
        return new string(buffer, 0, len);
    }

    public virtual void TestIvAdjectives()
    {
        Check("aktiv", "aktiv", "aktive", "aktivet", "aktivit");
        Check("masiv", "masiv", "masive");
        Check("pasiv", "pasiv", "pasive");
        Check("intensiv", "intensiv", "intensive");
        Check("bashk", "bashkesi", "bashkesia", "bashkesive");
        Check("njes", "njesi", "njesia", "njesive");
        Check("ushtr", "ushtri", "ushtria", "ushtrive");
    }

    public virtual void TestEmNouns()
    {
        Check("bag", "bagem", "bagmi", "bagmit");
        Check("fil", "film", "filmi", "filmat");
        Check("rit", "ritem", "ritmi", "ritmin");
    }

    public virtual void TestSeEnding()
    {
        Check("shtep", "shtepise");
        Check("lir", "lirise");
        Check("autobus", "autobus", "autobusi", "autobuse", "autobusat");
        Check("baldos", "baldose", "baldosa");
        Check("ananas", "ananas", "ananasi", "ananase");
        // the Gheg genitive -s needs a word of five letters; in rris and abis the s is the root
        Check("rris", "rris");
        Check("abis", "abis", "abisi");
        Check("lir", "liris", "liri");
    }

    public virtual void TestPalatalPlurals()
    {
        Check("mik", "mik", "miku", "mikun", "mikut", "miq", "miqte", "miqt", "miqve", "miqsh");
        Check("zog", "zog", "zogu", "zogun", "zogut", "zogj", "zogjte", "zogjve", "zogjsh");
        Check(
            "popuj",
            "popull",
            "populli",
            "popullin",
            "popullit",
            "popuj",
            "popujt",
            "popujve",
            "popujsh");
        Check("shok", "shok", "shoku", "shokun", "shoqe", "shoqja", "shoqen");
        // the endings -të -t -sh are not touched elsewhere
        Check("drejt", "drejt", "drejte", "drejta");
        Check("shenjt", "shenjte", "shenjta");
        Check("lart", "lart", "larte", "larta");
        // consonant + q is palatalized too (ujk / ujq, peshk / peshq)
        Check("ujk", "ujk", "ujku", "ujq", "ujqit", "ujqve");
        Check("peshk", "peshk", "peshku", "peshq", "peshqit");
    }

    public virtual void TestConsonantClusters()
    {
        Check("shtet", "shtet", "shteti", "shtetin", "shtetet", "shteteve");
        Check("shtat", "shtate", "shtatit");
        Check("sht", "shtoj", "shtohet");
        Check("shpat", "shpate", "shpata");
        Check("shpet", "shpetim", "shpetoj", "shpetuar");
        Check("shp", "shpi", "shpija");
        Check("zgjat", "zgjat", "zgjatet", "zgjatur", "zgjatje");
        Check("zgj", "zgjoj", "zgjohem", "zgjim");
        Check("ngjit", "ngjit", "ngjitet", "ngjitur", "ngjitje");
        Check("ngj", "ngjashem");
        Check("dhjet", "dhjete", "dhjeta");
        Check("shqet", "shqetesim", "shqetesimi", "shqetesoj", "shqetesuar", "shqetesohet");
        Check("shq", "shquar", "shqisa");
        Check("shk", "shkoj", "shkoi", "shkuar");
        // a vowel and a digraph is a root, and keeps its endings coming off
        Check("udh", "udhe", "udha", "udhat");
        Check("arr", "arre", "arrat");
        // so is a consonant and sh, which goes on in derivations
        Check("fsh", "fshat", "fshati", "fshatar", "fshatare");
    }

    public virtual void TestUtEndings()
    {
        Check("mik", "mik", "miku", "mikut");
        Check("zog", "zog", "zogu", "zogut");
        Check("allah", "allah", "allahu", "allahut");
        Check("dhe", "dhe", "dheu", "dheut");
        Check("kushtetut", "kushtetute", "kushtetuta", "kushtetutes");
        Check("kusht", "kusht", "kushti", "kushtet");
        Check("institut", "institut", "instituti", "institutin");
        Check("valut", "valute", "valuta", "valutes");
        Check("val", "vale", "vala", "valet");
        Check("keput", "keput", "keputur", "keputje");
        Check("minut", "minute", "minuta", "minutat");
        Check("hajdut", "hajdut", "hajduti", "hajdutet");
    }

    public virtual void TestShAfterF()
    {
        Check("kafsh", "kafshe", "kafsha", "kafshet", "kafshoj", "kafshim");
        Check("kaf", "kafe", "kafeja");
        Check("kofsh", "kofshe", "kofsha", "kofshet");
        Check("rrafsh", "rrafsh", "rrafshi", "rrafshoj");
        Check("pun", "punofsh", "punofsha", "punoj");
        Check("hap", "hapsh", "hapsha", "hapshim", "hapim");
    }

    public virtual void TestEjVerbs()
    {
        Check("kth", "kthej", "kthen", "kthejme", "kthejne", "ktheva", "ktheu", "kthyer", "kthim");
        Check(
            "sherb", "sherbej", "sherben", "sherbejme", "sherbeva", "sherbyer", "sherbim", "sherbetor");
        Check("perkth", "perkthej", "perkthyer", "perkthim");
    }

    public virtual void TestIstNouns()
    {
        Check("art", "art", "arti", "artist", "artiste", "artistet");
        Check("kapital", "kapital", "kapitali", "kapitalist", "kapitalistet");
        Check("aktiv", "aktiv", "aktive", "aktivist", "aktiviste");
        Check("brakt", "braktis", "braktiste", "braktisur", "braktisje");
    }

    public virtual void TestEnjPlurals()
    {
        Check("shtrenjt", "shtrenjte", "shtrenjta", "shtrenjtit");
        Check("shtr", "shtrat", "shtrati", "shtroj", "shtrese");
        Check("perr", "perrua", "perrenj", "perrenjte");
    }

    public virtual void TestKnownConflations()
    {
        Check("qendr", "qender", "qendra", "qendroj", "qendrim");
        Check("mes", "mes", "mesoj", "mesim");
        Check("der", "dere", "dermoj");
        Check("bot", "bote", "botoj", "botim");
        Check("hek", "hekur", "heq");
        Check("bet", "beton", "betoj", "beteje");
        Check("ver", "veri", "vere");
        Check("drek", "dreke", "dreq");
    }

    public virtual void TestItetNouns()
    {
        Check("dinjitet", "dinjitet", "dinjiteti", "dinjitetin", "dinjitetit");
        Check(
            "universitet",
            "universitet",
            "universiteti",
            "universitetin",
            "universitetet",
            "universiteteve");
        // the universe keeps a key of its own; the adjective universitar loses its -tar and joins it
        Check("univers", "univers", "universi", "universin", "universitar");
        Check("qyt", "qytet", "qyteti", "qytetin", "qytetit", "qytete", "qytetet", "qyteteve");
        Check("shtet", "shtet", "shteti", "shtetin", "shtetet", "shteteve");
        Check("vit", "vit", "viti", "vitin", "vitit", "vite", "vitet", "viteve");
        Check("prit", "pritet", "pritur", "prita");
    }

    public virtual void TestPlaceNames()
    {
        Check("kos", "kosove", "kosova", "kosoven", "kosoves");
        Check("kosovar", "kosovar", "kosovare", "kosovaret", "kosovareve");
        Check("shqipr", "shqiperi", "shqiperia", "shqiperine", "shqiperise");
        Check("tiran", "tirane", "tirana", "tiranen", "tiranes");
        Check("prisht", "prishtine", "prishtina", "prishtinen", "prishtines");
    }

    public virtual void TestAdjectives()
    {
        Check("evropian", "evropian", "evropiane", "evropianet");
        Check("vecant", "vecante", "vecanta");
        Check("mes", "mesem", "mesme", "mesmja");
        Check("sot", "sot", "sotem", "sotme");
        Check("lasht", "lashte", "lashtem", "lashta");
        Check("dur", "durueshem", "durueshme");
        Check("buk", "bukur", "bukura", "bukurat");
    }

    public virtual void TestIzemNouns()
    {
        Check("socializm", "socializem", "socializmi", "socializmin", "socializmit");
        Check("organizm", "organizem", "organizmi", "organizmat", "organizmave");
    }

    public virtual void TestClassOneVerbs()
    {
        Check(
            "pun",
            "punoj",
            "punon",
            "punojme",
            "punoni",
            "punojne",
            "punoja",
            "punoje",
            "punonte",
            "punonim",
            "punonit",
            "punonin",
            "punova",
            "punove",
            "punoi",
            "punuam",
            "punuat",
            "punuan",
            "punuar",
            "puno",
            "punosh",
            "punofsha",
            "punofte",
            "punofshim",
            "punuaka",
            "punuakam",
            "punuakan",
            "punuake",
            "punuakemi",
            "punuakeni",
            "punuakesh",
            "punuakesha",
            "punuakeshe",
            "punuakeshim",
            "punuakeshin",
            "punuakeshit");
        Check("mes", "mesoj", "meson", "mesojme", "mesuan", "mesuar", "meso", "mesosh");
        Check("shk", "shkoj", "shkon", "shkova", "shkoi", "shkuan", "shkuar");
    }

    public virtual void TestUajVerbs()
    {
        Check(
            "shkr",
            "shkruaj",
            "shkruan",
            "shkruajme",
            "shkruani",
            "shkruajne",
            "shkrova",
            "shkroi",
            "shkruar",
            "shkrim",
            "shkrimi",
            "shkrimet");
    }

    public virtual void TestClassTwoVerbs()
    {
        Check(
            "hap",
            "hap",
            "hapim",
            "hapin",
            "hapni",
            "hapsh",
            "hapnim",
            "hapnit",
            "hapnin",
            "hapa",
            "hape",
            "hapi",
            "hapur",
            "hapem",
            "hapesh",
            "hapet",
            "hapemi",
            "hapeni",
            "hapen",
            "hapej",
            "hapesha",
            "hapeshe",
            "hapeshim",
            "hapeshin",
            "hapeshit",
            "hapja",
            "hapje",
            "hapsha",
            "hapshim");
    }

    public virtual void TestPassive()
    {
        Check(
            "gez",
            "gezoj",
            "gezon",
            "gezuar",
            "gezohem",
            "gezohesh",
            "gezohet",
            "gezohemi",
            "gezoheni",
            "gezohen",
            "gezohej",
            "gezohesha",
            "gezoheshe",
            "gezoheshim",
            "gezoheshin",
            "gezoheshit",
            "gezohu",
            "gezohuni");
        Check("pun", "punohet", "punohen", "punohej");
        Check("lex", "lexoj", "lexo", "lexohet", "lexohen");
    }

    public virtual void TestDerivation()
    {
        // durim (patience), duroj (endure), durimtar (patient one), durueshëm (enduring)
        Check(
            "dur",
            "durim",
            "durimi",
            "durimin",
            "durimtar",
            "durimtaret",
            "durimtareve",
            "duroj",
            "duroni",
            "duruan",
            "durueshem",
            "durueshme");
        // besim (faith), besoj (believe), besimtar (believer)
        Check("bes", "besim", "besimi", "besimtar", "besimtaret", "beson", "besoj", "besuan", "besuar");
        // punë (work), punëtor (worker), punoj (work)
        Check("pun", "pune", "punet", "punetor", "punetori", "punetoret", "punoj");
        // mëshirë (mercy), mëshirues (merciful), mëshiron (has mercy)
        Check("meshir", "meshire", "meshira", "meshirues", "meshiruesit", "meshiron");
        // mësoj (learn/teach), mësim (lesson), mësues (teacher)
        Check("mes", "mesim", "mesimi", "mesimet", "mesues", "mesuesi", "mesuesit", "mesuesve");
        // shqip (Albanian language), shqiptar (Albanian person)
        Check(
            "shqip",
            "shqip",
            "shqipe",
            "shqipja",
            "shqiptar",
            "shqiptari",
            "shqiptare",
            "shqiptaret",
            "shqiptareve");
        // drejt (straight), e drejta (the right), drejtësi (justice)
        Check("drejt", "drejt", "drejte", "drejta", "drejtesi", "drejtesia");
        // lirë (free), liri (freedom), lirisht (freely)
        Check("lir", "lire", "liri", "liria", "lirisht");
    }

    public virtual void TestGhegVerbs()
    {
        Check(
            "pun",
            "punue",
            "punu",
            "punun",
            "punuem",
            "punojsha",
            "punojshe",
            "punojshim",
            "punojshit",
            "punojshin",
            "punoj",
            "punuar",
            "punova");
        Check("shk", "shkue", "shkoj", "shkova", "shkuar");
        Check("hap", "hapun", "hapur", "hapsha", "hapshe");
        Check("hangr", "hanger", "hangrun", "hangri");
        Check("kqyr", "kqyr", "kqyrun", "kqyri");
        Check("ardh", "ardhe", "ardhun", "ardhur");
        Check("dal", "dale", "dalun", "dalur");
    }

    public virtual void TestGhegNouns()
    {
        Check("shp", "shpi", "shpija", "shpin", "shpis", "shpive");
        Check("shqyp", "shqypni", "shqypnia", "shqypnis");
        Check("nan", "nane", "nana", "nanes", "nanen");
        Check("shqyp", "shqyptar", "shqyptari", "shqyptarit", "shqyptarve");
        Check("lir", "liri", "liris", "liria", "lirise");
    }

    public virtual void TestWordsInO()
    {
        Check("rad", "radio", "radioja", "radion");
        Check("fot", "foto", "fotoja", "foton");
    }

    public virtual void TestShortWords()
    {
        Check("dhe", "dhe");
        Check("uje", "uje");
        Check("ata", "ata");
        Check("ne", "ne");
        Check("mik", "miq");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("durimi"), false);
        Analyzer a = new KeywordAnalyzer(exclusionSet);
        CheckOneTerm(a, "durimi", "durimi");
        a.Dispose();
    }

    private sealed class KeywordAnalyzer : Analyzer
    {
        private readonly CharArraySet exclusionSet;

        public KeywordAnalyzer(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new AlbanianLightStemFilter(sink));
        }
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new EmptyAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class EmptyAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new AlbanianLightStemFilter(tokenizer));
        }
    }
}

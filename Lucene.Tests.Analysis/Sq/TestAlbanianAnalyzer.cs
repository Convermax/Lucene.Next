using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Util;
using System;

namespace Lucene.Analysis.Sq;

/// <summary>Test the Albanian analyzer</summary>
public class TestAlbanianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>This test fails with NPE when the stopwords file is missing in classpath</summary>
    public virtual void TestResourcesAvailable()
    {
        new AlbanianAnalyzer().Dispose();
    }

    public virtual void TestStopwords()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "Çfarë është durimi?", new string[] { "dur" });
        // the stop list matches the spelling without diacritics as well
        AssertAnalyzesTo(a, "Cfare eshte durimi?", new string[] { "dur" });
        a.Dispose();
    }

    public virtual void TestCustomStopwords()
    {
        Analyzer a = new AlbanianAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(a, "Çfarë është durimi?", new string[] { "qfar", "esht", "dur" });
        a.Dispose();
    }

    public virtual void TestTypedSpellings()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "kryeneç kryeneq kryenec", new string[] { "kryenek", "kryenek", "kryenek" });
        AssertAnalyzesTo(a, "çdo qdo cdo çka qka cka", new string[] { });
        AssertAnalyzesTo(a, "mik miq miqtë miqve", new string[] { "mik", "mik", "mik", "mik" });
        AssertAnalyzesTo(a, "Qka ke qdo dite?", new string[] { "dit" });
        // kec (a kid goat) is not keq (bad), which is a stop word: the real c-words keep their c
        AssertAnalyzesTo(a, "kec keca keq", new string[] { "kec", "kec" });
        a.Dispose();
        // çfarë is a stop word; without the list its three spellings are one stem
        Analyzer noStop = new AlbanianAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(noStop, "çfarë qfare cfare", new string[] { "qfar", "qfar", "qfar" });
        // cili and cilët are stop words too; without the list their real c shows in the stem
        AssertAnalyzesTo(
            noStop,
            "cili cilët secili copë forcë",
            new string[] { "cil", "cil", "secil", "cop", "forc" });
        noStop.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "durimtarët", new string[] { "dur" });
        AssertAnalyzesTo(a, "durim", new string[] { "dur" });
        a.Dispose();
    }

    /// <summary>Normalization runs before stemming: ë/ç folding and apostrophe removal</summary>
    public virtual void TestNormalization()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "Kur'ani Kur\u2019anit kuran", new string[] { "kuran", "kuran", "kuran" });
        AssertAnalyzesTo(a, "mëshirë meshire", new string[] { "meshir", "meshir" });
        a.Dispose();
    }

    /// <summary>The query-time normalization chain folds the same way as the index-time chain.</summary>
    public virtual void TestNormalize()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertEquals(new BytesRef("kurani"), a.Normalize("dummy", "Kur'ani"));
        AssertEquals(new BytesRef("eshte"), a.Normalize("dummy", "Është"));
        a.Dispose();
    }

    public virtual void TestRilindjaPoetry()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(
            a,
            "O malet' e Shqipërisë e ju o lisat' e gjatë! Fushat e gjera me lule, q'u kam ndër mënt dit' e natë!",
            new string[]
            {
                "o", "mal", "shqipr", "o", "lis", "fush", "gjr", "lul", "ment", "dit", "nat"
            });
        AssertAnalyzesTo(
            a,
            "Rreth flamurit të përbashkuar, me një dëshirë e një qëllim, të gjith' atij duke u betuar, të lidhim besën për shpëtim.",
            new string[] { "flam", "perbashk", "deshir", "qell", "bet", "lidh", "bes", "shpet" });
        a.Dispose();
    }

    public virtual void TestGhegText()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "Ndihmo, Zot, si m'ke ndihmue!", new string[] { "ndihm", "zot", "ndihm" });
        AssertAnalyzesTo(
            a,
            "Shpija e shqyptarit âsht e Zotit dhe e mikut.",
            new string[] { "shp", "shqyp", "zot", "mik" });
        a.Dispose();
    }

    public virtual void TestGhegEveryday()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(a, "A po vjen me shkue n'shpi?", new string[] { "shk", "shp" });
        AssertAnalyzesTo(a, "Kena punue shum sot.", new string[] { "pun", "sot" });
        AssertAnalyzesTo(a, "S'kam kohë me t'ndihmue.", new string[] { "koh", "ndihm" });
        AssertAnalyzesTo(a, "Kjo âsht shpija e nânës.", new string[] { "shp", "nan" });
        AssertAnalyzesTo(a, "Qysh je? Tash po vij.", new string[] { "vij" });
        AssertAnalyzesTo(a, "Çka ke bâ? Hiq, kurrgjâ.", new string[] { "ba", "kurrg" });
        a.Dispose();
    }

    public virtual void TestLegalText()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(
            a,
            "Republika e Kosovës është shtet i pavarur, sovran, demokratik, unik dhe i pandashëm.",
            new string[] { "republik", "kos", "shtet", "pavar", "sovran", "demokratik", "unik", "pand" });
        AssertAnalyzesTo(
            a,
            "Të gjithë njerëzit lindin të lirë dhe të barabartë në dinjitet dhe në të drejta.",
            new string[] { "njerez", "lind", "lir", "barabart", "dinjitet", "drejt" });
        AssertAnalyzesTo(
            a,
            "Ata kanë arsye dhe ndërgjegje dhe duhet të sillen ndaj njëri-tjetrit me frymë vëllazërimi.",
            new string[] { "arsy", "ndergjeg", "duh", "sill", "njr", "tjetr", "frym", "vellazer" });
        a.Dispose();
    }

    public virtual void TestEncyclopedicText()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(
            a,
            "Gjuha shqipe është gjuhë dhe degë e veçantë e familjes indo-evropiane.",
            new string[] { "gjuh", "shqip", "gjuh", "deg", "veqant", "famil", "ind", "evropian" });
        AssertAnalyzesTo(
            a,
            "Shqipja është gjuha zyrtare e Shqipërisë dhe Kosovës.",
            new string[] { "shqip", "gjuh", "zyr", "shqipr", "kos" });
        AssertAnalyzesTo(
            a,
            "Shqipëria është një shtet në Europën Juglindore.",
            new string[] { "shqipr", "shtet", "europ", "juglindor" });
        AssertAnalyzesTo(
            a,
            "Naim Frashëri ka qenë poeti më i madh i Rilindjes Kombëtare.",
            new string[] { "naim", "frashr", "poet", "madh", "rilind", "komb" });
        AssertAnalyzesTo(
            a,
            "Kjo kushtetutë përkufizon Shqipërinë si republikë parlamentare, shtet unitar e të pandashëm.",
            new string[]
            {
                "kushtetut", "perkufiz", "shqipr", "republik", "parlam", "shtet", "uni", "pand"
            });
        AssertAnalyzesTo(
            a,
            "Tradita e shqiptarëve për rregull dhe ligj është e vjetër.",
            new string[] { "trad", "shqip", "rreguj", "lig", "vjetr" });
        AssertAnalyzesTo(
            a,
            "Kanuni i Lekë Dukagjinit u ka shërbyer shqiptarëve për ta ruajtur vetëqeverisjen e tyre.",
            new string[] { "kan", "lek", "dukag", "sherb", "shqip", "ruajt", "veteqevr" });
        AssertAnalyzesTo(
            a,
            "Sipas Kanunit, vendime të rëndësishme merren nga kuvendet e pleqve.",
            new string[] { "kan", "vend", "rend", "merr", "kuvend", "plek" });
        a.Dispose();
    }

    public virtual void TestReligiousText()
    {
        Analyzer a = new AlbanianAnalyzer();
        AssertAnalyzesTo(
            a, "Kërkoni ndihmë me durim dhe me namaz", new string[] { "kerk", "ndihm", "dur", "namaz" });
        AssertAnalyzesTo(
            a,
            "Me emrin e All-llahut, Mëshiruesit, Mëshirëbërësit!",
            new string[] { "emr", "all", "llah", "meshir", "meshirebr" });
        AssertAnalyzesTo(a, "besimtarët besuan", new string[] { "bes", "bes" });
        AssertAnalyzesTo(a, "Zoti i botëve", new string[] { "zot", "bot" });
        a.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("durimi");
        Analyzer a = new AlbanianAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "durimi durim", new string[] { "durimi", "dur" });
        a.Dispose();
    }

    /// <summary>blast some random strings through the analyzer</summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AlbanianAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}

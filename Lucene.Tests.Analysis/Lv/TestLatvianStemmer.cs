using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Lv;
public class TestLatvianStemmer : BaseTokenStreamTestCase
{
    private Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new LatvianStemFilter(tokenizer));
        }
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    public virtual void TestNouns1()
    {
        // decl. I
        // nom. sing.
        CheckOneTerm(a, "tēvs", "tēv");
        // nom. pl.
        CheckOneTerm(a, "tēvi", "tēv");
        // gen. sing.
        CheckOneTerm(a, "tēva", "tēv");
        // gen. pl.
        CheckOneTerm(a, "tēvu", "tēv");
        // dat. sing.
        CheckOneTerm(a, "tēvam", "tēv");
        // dat. pl.
        CheckOneTerm(a, "tēviem", "tēv");
        // acc. sing.
        CheckOneTerm(a, "tēvu", "tēv");
        // acc. pl.
        CheckOneTerm(a, "tēvus", "tēv");
        // loc. sing.
        CheckOneTerm(a, "tēvā", "tēv");
        // loc. pl.
        CheckOneTerm(a, "tēvos", "tēv");
        // voc. sing.
        CheckOneTerm(a, "tēvs", "tēv");
        // voc. pl.
        CheckOneTerm(a, "tēvi", "tēv");
    }

    /// <summary>
    /// decl II nouns with (s,t) -&gt; š and (d,z) -&gt; ž palatalization will generally conflate to
    /// two stems due to the ambiguity (plural and singular).
    /// </summary>
    public virtual void TestNouns2()
    {
        // decl. II
        // c -> č palatalization
        // nom. sing.
        CheckOneTerm(a, "lācis", "lāc");
        // nom. pl.
        CheckOneTerm(a, "lāči", "lāc");
        // gen. sing.
        CheckOneTerm(a, "lāča", "lāc");
        // gen. pl.
        CheckOneTerm(a, "lāču", "lāc");
        // dat. sing.
        CheckOneTerm(a, "lācim", "lāc");
        // dat. pl.
        CheckOneTerm(a, "lāčiem", "lāc");
        // acc. sing.
        CheckOneTerm(a, "lāci", "lāc");
        // acc. pl.
        CheckOneTerm(a, "lāčus", "lāc");
        // loc. sing.
        CheckOneTerm(a, "lācī", "lāc");
        // loc. pl.
        CheckOneTerm(a, "lāčos", "lāc");
        // voc. sing.
        CheckOneTerm(a, "lāci", "lāc");
        // voc. pl.
        CheckOneTerm(a, "lāči", "lāc");
        // n -> ņ palatalization
        // nom. sing.
        CheckOneTerm(a, "akmens", "akmen");
        // nom. pl.
        CheckOneTerm(a, "akmeņi", "akmen");
        // gen. sing.
        CheckOneTerm(a, "akmens", "akmen");
        // gen. pl.
        CheckOneTerm(a, "akmeņu", "akmen");
        // dat. sing.
        CheckOneTerm(a, "akmenim", "akmen");
        // dat. pl.
        CheckOneTerm(a, "akmeņiem", "akmen");
        // acc. sing.
        CheckOneTerm(a, "akmeni", "akmen");
        // acc. pl.
        CheckOneTerm(a, "akmeņus", "akmen");
        // loc. sing.
        CheckOneTerm(a, "akmenī", "akmen");
        // loc. pl.
        CheckOneTerm(a, "akmeņos", "akmen");
        // voc. sing.
        CheckOneTerm(a, "akmens", "akmen");
        // voc. pl.
        CheckOneTerm(a, "akmeņi", "akmen");
        // no palatalization
        // nom. sing.
        CheckOneTerm(a, "kurmis", "kurm");
        // nom. pl.
        CheckOneTerm(a, "kurmji", "kurm");
        // gen. sing.
        CheckOneTerm(a, "kurmja", "kurm");
        // gen. pl.
        CheckOneTerm(a, "kurmju", "kurm");
        // dat. sing.
        CheckOneTerm(a, "kurmim", "kurm");
        // dat. pl.
        CheckOneTerm(a, "kurmjiem", "kurm");
        // acc. sing.
        CheckOneTerm(a, "kurmi", "kurm");
        // acc. pl.
        CheckOneTerm(a, "kurmjus", "kurm");
        // loc. sing.
        CheckOneTerm(a, "kurmī", "kurm");
        // loc. pl.
        CheckOneTerm(a, "kurmjos", "kurm");
        // voc. sing.
        CheckOneTerm(a, "kurmi", "kurm");
        // voc. pl.
        CheckOneTerm(a, "kurmji", "kurm");
    }

    public virtual void TestNouns3()
    {
        // decl III
        // nom. sing.
        CheckOneTerm(a, "lietus", "liet");
        // nom. pl.
        CheckOneTerm(a, "lieti", "liet");
        // gen. sing.
        CheckOneTerm(a, "lietus", "liet");
        // gen. pl.
        CheckOneTerm(a, "lietu", "liet");
        // dat. sing.
        CheckOneTerm(a, "lietum", "liet");
        // dat. pl.
        CheckOneTerm(a, "lietiem", "liet");
        // acc. sing.
        CheckOneTerm(a, "lietu", "liet");
        // acc. pl.
        CheckOneTerm(a, "lietus", "liet");
        // loc. sing.
        CheckOneTerm(a, "lietū", "liet");
        // loc. pl.
        CheckOneTerm(a, "lietos", "liet");
        // voc. sing.
        CheckOneTerm(a, "lietus", "liet");
        // voc. pl.
        CheckOneTerm(a, "lieti", "liet");
    }

    public virtual void TestNouns4()
    {
        // decl IV
        // nom. sing.
        CheckOneTerm(a, "lapa", "lap");
        // nom. pl.
        CheckOneTerm(a, "lapas", "lap");
        // gen. sing.
        CheckOneTerm(a, "lapas", "lap");
        // gen. pl.
        CheckOneTerm(a, "lapu", "lap");
        // dat. sing.
        CheckOneTerm(a, "lapai", "lap");
        // dat. pl.
        CheckOneTerm(a, "lapām", "lap");
        // acc. sing.
        CheckOneTerm(a, "lapu", "lap");
        // acc. pl.
        CheckOneTerm(a, "lapas", "lap");
        // loc. sing.
        CheckOneTerm(a, "lapā", "lap");
        // loc. pl.
        CheckOneTerm(a, "lapās", "lap");
        // voc. sing.
        CheckOneTerm(a, "lapa", "lap");
        // voc. pl.
        CheckOneTerm(a, "lapas", "lap");
        // nom. sing.
        CheckOneTerm(a, "puika", "puik");
        // nom. pl.
        CheckOneTerm(a, "puikas", "puik");
        // gen. sing.
        CheckOneTerm(a, "puikas", "puik");
        // gen. pl.
        CheckOneTerm(a, "puiku", "puik");
        // dat. sing.
        CheckOneTerm(a, "puikam", "puik");
        // dat. pl.
        CheckOneTerm(a, "puikām", "puik");
        // acc. sing.
        CheckOneTerm(a, "puiku", "puik");
        // acc. pl.
        CheckOneTerm(a, "puikas", "puik");
        // loc. sing.
        CheckOneTerm(a, "puikā", "puik");
        // loc. pl.
        CheckOneTerm(a, "puikās", "puik");
        // voc. sing.
        CheckOneTerm(a, "puika", "puik");
        // voc. pl.
        CheckOneTerm(a, "puikas", "puik");
    }

    /// <summary>
    /// Genitive plural forms with (s,t) -&gt; š and (d,z) -&gt; ž will not conflate due to ambiguity.
    /// </summary>
    public virtual void TestNouns5()
    {
        // decl V
        // l -> ļ palatalization
        // nom. sing.
        CheckOneTerm(a, "egle", "egl");
        // nom. pl.
        CheckOneTerm(a, "egles", "egl");
        // gen. sing.
        CheckOneTerm(a, "egles", "egl");
        // gen. pl.
        CheckOneTerm(a, "egļu", "egl");
        // dat. sing.
        CheckOneTerm(a, "eglei", "egl");
        // dat. pl.
        CheckOneTerm(a, "eglēm", "egl");
        // acc. sing.
        CheckOneTerm(a, "egli", "egl");
        // acc. pl.
        CheckOneTerm(a, "egles", "egl");
        // loc. sing.
        CheckOneTerm(a, "eglē", "egl");
        // loc. pl.
        CheckOneTerm(a, "eglēs", "egl");
        // voc. sing.
        CheckOneTerm(a, "egle", "egl");
        // voc. pl.
        CheckOneTerm(a, "egles", "egl");
    }

    public virtual void TestNouns6()
    {
        // decl VI
        // no palatalization
        // nom. sing.
        CheckOneTerm(a, "govs", "gov");
        // nom. pl.
        CheckOneTerm(a, "govis", "gov");
        // gen. sing.
        CheckOneTerm(a, "govs", "gov");
        // gen. pl.
        CheckOneTerm(a, "govju", "gov");
        // dat. sing.
        CheckOneTerm(a, "govij", "gov");
        // dat. pl.
        CheckOneTerm(a, "govīm", "gov");
        // acc. sing.
        CheckOneTerm(a, "govi ", "gov");
        // acc. pl.
        CheckOneTerm(a, "govis", "gov");
        // inst. sing.
        CheckOneTerm(a, "govi ", "gov");
        // inst. pl.
        CheckOneTerm(a, "govīm", "gov");
        // loc. sing.
        CheckOneTerm(a, "govī", "gov");
        // loc. pl.
        CheckOneTerm(a, "govīs", "gov");
        // voc. sing.
        CheckOneTerm(a, "govs", "gov");
        // voc. pl.
        CheckOneTerm(a, "govis", "gov");
    }

    public virtual void TestAdjectives()
    {
        // indef. nom. masc. sing.
        CheckOneTerm(a, "zils", "zil");
        // def. nom. masc. sing.
        CheckOneTerm(a, "zilais", "zil");
        // indef. nom. masc. pl.
        CheckOneTerm(a, "zili", "zil");
        // def. nom. masc. pl.
        CheckOneTerm(a, "zilie", "zil");
        // indef. nom. fem. sing.
        CheckOneTerm(a, "zila", "zil");
        // def. nom. fem. sing.
        CheckOneTerm(a, "zilā", "zil");
        // indef. nom. fem. pl.
        CheckOneTerm(a, "zilas", "zil");
        // def. nom. fem. pl.
        CheckOneTerm(a, "zilās", "zil");
        // indef. gen. masc. sing.
        CheckOneTerm(a, "zila", "zil");
        // def. gen. masc. sing.
        CheckOneTerm(a, "zilā", "zil");
        // indef. gen. masc. pl.
        CheckOneTerm(a, "zilu", "zil");
        // def. gen. masc. pl.
        CheckOneTerm(a, "zilo", "zil");
        // indef. gen. fem. sing.
        CheckOneTerm(a, "zilas", "zil");
        // def. gen. fem. sing.
        CheckOneTerm(a, "zilās", "zil");
        // indef. gen. fem. pl.
        CheckOneTerm(a, "zilu", "zil");
        // def. gen. fem. pl.
        CheckOneTerm(a, "zilo", "zil");
        // indef. dat. masc. sing.
        CheckOneTerm(a, "zilam", "zil");
        // def. dat. masc. sing.
        CheckOneTerm(a, "zilajam", "zil");
        // indef. dat. masc. pl.
        CheckOneTerm(a, "ziliem", "zil");
        // def. dat. masc. pl.
        CheckOneTerm(a, "zilajiem", "zil");
        // indef. dat. fem. sing.
        CheckOneTerm(a, "zilai", "zil");
        // def. dat. fem. sing.
        CheckOneTerm(a, "zilajai", "zil");
        // indef. dat. fem. pl.
        CheckOneTerm(a, "zilām", "zil");
        // def. dat. fem. pl.
        CheckOneTerm(a, "zilajām", "zil");
        // indef. acc. masc. sing.
        CheckOneTerm(a, "zilu", "zil");
        // def. acc. masc. sing.
        CheckOneTerm(a, "zilo", "zil");
        // indef. acc. masc. pl.
        CheckOneTerm(a, "zilus", "zil");
        // def. acc. masc. pl.
        CheckOneTerm(a, "zilos", "zil");
        // indef. acc. fem. sing.
        CheckOneTerm(a, "zilu", "zil");
        // def. acc. fem. sing.
        CheckOneTerm(a, "zilo", "zil");
        // indef. acc. fem. pl.
        CheckOneTerm(a, "zilās", "zil");
        // def. acc. fem. pl.
        CheckOneTerm(a, "zilās", "zil");
        // indef. loc. masc. sing.
        CheckOneTerm(a, "zilā", "zil");
        // def. loc. masc. sing.
        CheckOneTerm(a, "zilajā", "zil");
        // indef. loc. masc. pl.
        CheckOneTerm(a, "zilos", "zil");
        // def. loc. masc. pl.
        CheckOneTerm(a, "zilajos", "zil");
        // indef. loc. fem. sing.
        CheckOneTerm(a, "zilā", "zil");
        // def. loc. fem. sing.
        CheckOneTerm(a, "zilajā", "zil");
        // indef. loc. fem. pl.
        CheckOneTerm(a, "zilās", "zil");
        // def. loc. fem. pl.
        CheckOneTerm(a, "zilajās", "zil");
        // voc. masc. sing.
        CheckOneTerm(a, "zilais", "zil");
        // voc. masc. pl.
        CheckOneTerm(a, "zilie", "zil");
        // voc. fem. sing.
        CheckOneTerm(a, "zilā", "zil");
        // voc. fem. pl.
        CheckOneTerm(a, "zilās", "zil");
    }

    /// <summary>
    /// Note: we intentionally don't handle the ambiguous (s,t) -&gt; š and (d,z) -&gt; ž
    /// </summary>
    public virtual void TestPalatalization()
    {
        // nom. sing.
        CheckOneTerm(a, "krāsns", "krāsn");
        // gen. pl.
        CheckOneTerm(a, "krāšņu", "krāsn");
        // nom. sing.
        CheckOneTerm(a, "zvaigzne", "zvaigzn");
        // gen. pl.
        CheckOneTerm(a, "zvaigžņu", "zvaigzn");
        // nom. sing.
        CheckOneTerm(a, "kāpslis", "kāpsl");
        // gen. pl.
        CheckOneTerm(a, "kāpšļu", "kāpsl");
        // nom. sing.
        CheckOneTerm(a, "zizlis", "zizl");
        // gen. pl.
        CheckOneTerm(a, "zižļu", "zizl");
        // nom. sing.
        CheckOneTerm(a, "vilnis", "viln");
        // gen. pl.
        CheckOneTerm(a, "viļņu", "viln");
        // nom. sing.
        CheckOneTerm(a, "lelle", "lell");
        // gen. pl.
        CheckOneTerm(a, "leļļu", "lell");
        // nom. sing.
        CheckOneTerm(a, "pinne", "pinn");
        // gen. pl.
        CheckOneTerm(a, "piņņu", "pinn");
        // nom. sing.
        CheckOneTerm(a, "rīkste", "rīkst");
        // gen. pl.
        CheckOneTerm(a, "rīkšu", "rīkst");
    }

    /// <summary>
    /// Test some length restrictions, we require a 3+ char stem, with at least one vowel.
    /// </summary>
    public virtual void TestLength()
    {
        // length
        CheckOneTerm(a, "usa", "usa");
        // vowel count
        CheckOneTerm(a, "60ms", "60ms");
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new LatvianStemFilter(tokenizer));
        }
    }
}
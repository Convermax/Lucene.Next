using Lucene.Analysis;
using Lucene.Analysis.Snowball;
using Lucene.Tests.Analysis;
using Org.Tartarus.Snowball.Ext;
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

namespace Lucene.Analysis.Lt;
public class TestLithuanianStemming : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(tokenizer, new SnowballFilter(tokenizer, new LithuanianStemmer()));
        }
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    public virtual void TestNounsI()
    {
        // n. decl. I (-as)
        // nom. sing.
        CheckOneTerm(a, "vaikas", "vaik");
        // nom. pl.
        CheckOneTerm(a, "vaikai", "vaik");
        // gen. sg.
        CheckOneTerm(a, "vaiko", "vaik");
        // gen. pl.
        CheckOneTerm(a, "vaikų", "vaik");
        // dat. sg.
        CheckOneTerm(a, "vaikui", "vaik");
        // dat. pl.
        CheckOneTerm(a, "vaikams", "vaik");
        // acc. sg.
        CheckOneTerm(a, "vaiką", "vaik");
        // acc. pl.
        CheckOneTerm(a, "vaikus", "vaik");
        // ins. sg.
        CheckOneTerm(a, "vaiku", "vaik");
        // ins. pl.
        CheckOneTerm(a, "vaikais", "vaik");
        // loc. sg.
        CheckOneTerm(a, "vaike", "vaik");
        // loc. pl.
        CheckOneTerm(a, "vaikuose", "vaik");
        // voc. sg.
        CheckOneTerm(a, "vaike", "vaik");
        // voc. pl.
        CheckOneTerm(a, "vaikai", "vaik");
        // n. decl. I (-is)
        // nom. sing.
        CheckOneTerm(a, "brolis", "brol");
        // nom. pl.
        CheckOneTerm(a, "broliai", "brol");
        // gen. sg.
        CheckOneTerm(a, "brolio", "brol");
        // gen. pl.
        CheckOneTerm(a, "brolių", "brol");
        // dat. sg.
        CheckOneTerm(a, "broliui", "brol");
        // dat. pl.
        CheckOneTerm(a, "broliams", "brol");
        // acc. sg.
        CheckOneTerm(a, "brolį", "brol");
        // acc. pl.
        CheckOneTerm(a, "brolius", "brol");
        // ins. sg.
        CheckOneTerm(a, "broliu", "brol");
        // ins. pl.
        CheckOneTerm(a, "broliais", "brol");
        // loc. sg.
        CheckOneTerm(a, "brolyje", "brol");
        // loc. pl.
        CheckOneTerm(a, "broliuose", "brol");
        // voc. sg.
        CheckOneTerm(a, "broli", "brol");
        // voc. pl.
        CheckOneTerm(a, "broliai", "brol");
        // n. decl. I (-ys)
        // note: some forms don't conflate
        // nom. sing.
        CheckOneTerm(a, "arklys", "arkl");
        // nom. pl.
        CheckOneTerm(a, "arkliai", "arkliai");
        // gen. sg.
        CheckOneTerm(a, "arklio", "arkl");
        // gen. pl.
        CheckOneTerm(a, "arklių", "arkl");
        // dat. sg.
        CheckOneTerm(a, "arkliui", "arkliui");
        // dat. pl.
        CheckOneTerm(a, "arkliams", "arkliam");
        // acc. sg.
        CheckOneTerm(a, "arklį", "arkl");
        // acc. pl.
        CheckOneTerm(a, "arklius", "arklius");
        // ins. sg.
        CheckOneTerm(a, "arkliu", "arkl");
        // ins. pl.
        CheckOneTerm(a, "arkliais", "arkliais");
        // loc. sg.
        CheckOneTerm(a, "arklyje", "arklyj");
        // loc. pl.
        CheckOneTerm(a, "arkliuose", "arkliuos");
        // voc. sg.
        CheckOneTerm(a, "arkly", "arkl");
        // voc. pl.
        CheckOneTerm(a, "arkliai", "arkliai");
    }

    public virtual void TestNounsII()
    {
        // n. decl II (-a)
        // nom. sing.
        CheckOneTerm(a, "motina", "motin");
        // nom. pl.
        CheckOneTerm(a, "motinos", "motin");
        // gen. sg.
        CheckOneTerm(a, "motinos", "motin");
        // gen. pl.
        CheckOneTerm(a, "motinų", "motin");
        // dat. sg.
        CheckOneTerm(a, "motinai", "motin");
        // dat. pl.
        CheckOneTerm(a, "motinoms", "motin");
        // acc. sg.
        CheckOneTerm(a, "motiną", "motin");
        // acc. pl.
        CheckOneTerm(a, "motinas", "motin");
        // ins. sg.
        CheckOneTerm(a, "motina", "motin");
        // ins. pl.
        CheckOneTerm(a, "motinomis", "motin");
        // loc. sg.
        CheckOneTerm(a, "motinoje", "motin");
        // loc. pl.
        CheckOneTerm(a, "motinose", "motin");
        // voc. sg.
        CheckOneTerm(a, "motina", "motin");
        // voc. pl.
        CheckOneTerm(a, "motinos", "motin");
        // n. decl II (-ė)
        // nom. sing.
        CheckOneTerm(a, "katė", "kat");
        // nom. pl.
        CheckOneTerm(a, "katės", "kat");
        // gen. sg.
        CheckOneTerm(a, "katės", "kat");
        // gen. pl.
        CheckOneTerm(a, "kačių", "kat");
        // dat. sg.
        CheckOneTerm(a, "katei", "kat");
        // dat. pl.
        CheckOneTerm(a, "katėms", "kat");
        // acc. sg.
        CheckOneTerm(a, "katę", "kat");
        // acc. pl.
        CheckOneTerm(a, "kates", "kat");
        // ins. sg.
        CheckOneTerm(a, "kate", "kat");
        // ins. pl.
        CheckOneTerm(a, "katėmis", "kat");
        // loc. sg.
        CheckOneTerm(a, "katėje", "kat");
        // loc. pl.
        CheckOneTerm(a, "katėse", "kat");
        // voc. sg.
        CheckOneTerm(a, "kate", "kat");
        // voc. pl.
        CheckOneTerm(a, "katės", "kat");
        // n. decl II (-ti)
        // nom. sing.
        CheckOneTerm(a, "pati", "pat");
        // nom. pl.
        CheckOneTerm(a, "pačios", "pat");
        // gen. sg.
        CheckOneTerm(a, "pačios", "pat");
        // gen. pl.
        CheckOneTerm(a, "pačių", "pat");
        // dat. sg.
        CheckOneTerm(a, "pačiai", "pat");
        // dat. pl.
        CheckOneTerm(a, "pačioms", "pat");
        // acc. sg.
        CheckOneTerm(a, "pačią", "pat");
        // acc. pl.
        CheckOneTerm(a, "pačias", "pat");
        // ins. sg.
        CheckOneTerm(a, "pačia", "pat");
        // ins. pl.
        CheckOneTerm(a, "pačiomis", "pat");
        // loc. sg.
        CheckOneTerm(a, "pačioje", "pat");
        // loc. pl.
        CheckOneTerm(a, "pačiose", "pat");
        // voc. sg.
        CheckOneTerm(a, "pati", "pat");
        // voc. pl.
        CheckOneTerm(a, "pačios", "pat");
    }

    public virtual void TestNounsIII()
    {
        // n. decl III-m
        // nom. sing.
        CheckOneTerm(a, "vagis", "vag");
        // nom. pl.
        CheckOneTerm(a, "vagys", "vag");
        // gen. sg.
        CheckOneTerm(a, "vagies", "vag");
        // gen. pl.
        CheckOneTerm(a, "vagių", "vag");
        // dat. sg.
        CheckOneTerm(a, "vagiui", "vag");
        // dat. pl.
        CheckOneTerm(a, "vagims", "vag");
        // acc. sg.
        CheckOneTerm(a, "vagį", "vag");
        // acc. pl.
        CheckOneTerm(a, "vagis", "vag");
        // ins. sg.
        CheckOneTerm(a, "vagimi", "vag");
        // ins. pl.
        CheckOneTerm(a, "vagimis", "vag");
        // loc. sg.
        CheckOneTerm(a, "vagyje", "vag");
        // loc. pl.
        CheckOneTerm(a, "vagyse", "vag");
        // voc. sg.
        CheckOneTerm(a, "vagie", "vag");
        // voc. pl.
        CheckOneTerm(a, "vagys", "vag");
        // n. decl III-f
        // nom. sing.
        CheckOneTerm(a, "akis", "ak");
        // nom. pl.
        CheckOneTerm(a, "akys", "ak");
        // gen. sg.
        CheckOneTerm(a, "akies", "ak");
        // gen. pl.
        CheckOneTerm(a, "akių", "ak");
        // dat. sg.
        CheckOneTerm(a, "akiai", "ak");
        // dat. pl.
        CheckOneTerm(a, "akims", "ak");
        // acc. sg.
        CheckOneTerm(a, "akį", "ak");
        // acc. pl.
        CheckOneTerm(a, "akis", "ak");
        // ins. sg.
        CheckOneTerm(a, "akimi", "ak");
        // ins. pl.
        CheckOneTerm(a, "akimis", "ak");
        // loc. sg.
        CheckOneTerm(a, "akyje", "ak");
        // loc. pl.
        CheckOneTerm(a, "akyse", "ak");
        // voc. sg.
        CheckOneTerm(a, "akie", "ak");
        // voc. pl.
        CheckOneTerm(a, "akys", "ak");
    }

    public virtual void TestNounsIV()
    {
        // n. decl IV (-us)
        // nom. sing.
        CheckOneTerm(a, "sūnus", "sūn");
        // nom. pl.
        CheckOneTerm(a, "sūnūs", "sūn");
        // gen. sg.
        CheckOneTerm(a, "sūnaus", "sūn");
        // gen. pl.
        CheckOneTerm(a, "sūnų", "sūn");
        // dat. sg.
        CheckOneTerm(a, "sūnui", "sūn");
        // dat. pl.
        CheckOneTerm(a, "sūnums", "sūn");
        // acc. sg.
        CheckOneTerm(a, "sūnų", "sūn");
        // acc. pl.
        CheckOneTerm(a, "sūnus", "sūn");
        // ins. sg.
        CheckOneTerm(a, "sūnumi", "sūn");
        // ins. pl.
        CheckOneTerm(a, "sūnumis", "sūn");
        // loc. sg.
        CheckOneTerm(a, "sūnuje", "sūn");
        // loc. pl.
        CheckOneTerm(a, "sūnuose", "sūn");
        // voc. sg.
        CheckOneTerm(a, "sūnau", "sūn");
        // voc. pl.
        CheckOneTerm(a, "sūnūs", "sūn");
        // n. decl IV (-ius)
        // nom. sing.
        CheckOneTerm(a, "profesorius", "profesor");
        // nom. pl.
        CheckOneTerm(a, "profesoriai", "profesor");
        // gen. sg.
        CheckOneTerm(a, "profesoriaus", "profesor");
        // gen. pl.
        CheckOneTerm(a, "profesorių", "profesor");
        // dat. sg.
        CheckOneTerm(a, "profesoriui", "profesor");
        // dat. pl.
        CheckOneTerm(a, "profesoriams", "profesor");
        // acc. sg.
        CheckOneTerm(a, "profesorių", "profesor");
        // acc. pl.
        CheckOneTerm(a, "profesorius", "profesor");
        // ins. sg.
        CheckOneTerm(a, "profesoriumi", "profesor");
        // ins. pl.
        CheckOneTerm(a, "profesoriais", "profesor");
        // loc. sg.
        CheckOneTerm(a, "profesoriuje", "profesor");
        // loc. pl.
        CheckOneTerm(a, "profesoriuose", "profesor");
        // voc. sg.
        CheckOneTerm(a, "profesoriau", "profesor");
        // voc. pl.
        CheckOneTerm(a, "profesoriai", "profesor");
    }

    public virtual void TestNounsV()
    {
        // n. decl V
        // note: gen.pl. doesn't conflate
        // nom. sing.
        CheckOneTerm(a, "vanduo", "vand");
        // nom. pl.
        CheckOneTerm(a, "vandenys", "vand");
        // gen. sg.
        CheckOneTerm(a, "vandens", "vand");
        // gen. pl.
        CheckOneTerm(a, "vandenų", "vanden");
        // dat. sg.
        CheckOneTerm(a, "vandeniui", "vand");
        // dat. pl.
        CheckOneTerm(a, "vandenims", "vand");
        // acc. sg.
        CheckOneTerm(a, "vandenį", "vand");
        // acc. pl.
        CheckOneTerm(a, "vandenis", "vand");
        // ins. sg.
        CheckOneTerm(a, "vandeniu", "vand");
        // ins. pl.
        CheckOneTerm(a, "vandenimis", "vand");
        // loc. sg.
        CheckOneTerm(a, "vandenyje", "vand");
        // loc. pl.
        CheckOneTerm(a, "vandenyse", "vand");
        // voc. sg.
        CheckOneTerm(a, "vandenie", "vand");
        // voc. pl.
        CheckOneTerm(a, "vandenys", "vand");
    }

    public virtual void TestAdjI()
    {
        // adj. decl I
        // m. nom. sing.
        CheckOneTerm(a, "geras", "ger");
        // m. nom. pl.
        CheckOneTerm(a, "geri", "ger");
        // m. gen. sg.
        CheckOneTerm(a, "gero", "ger");
        // m. gen. pl.
        CheckOneTerm(a, "gerų", "ger");
        // m. dat. sg.
        CheckOneTerm(a, "geram", "ger");
        // m. dat. pl.
        CheckOneTerm(a, "geriems", "ger");
        // m. acc. sg.
        CheckOneTerm(a, "gerą", "ger");
        // m. acc. pl.
        CheckOneTerm(a, "gerus", "ger");
        // m. ins. sg.
        CheckOneTerm(a, "geru", "ger");
        // m. ins. pl.
        CheckOneTerm(a, "gerais", "ger");
        // m. loc. sg.
        CheckOneTerm(a, "gerame", "ger");
        // m. loc. pl.
        CheckOneTerm(a, "geruose", "ger");
        // f. nom. sing.
        CheckOneTerm(a, "gera", "ger");
        // f. nom. pl.
        CheckOneTerm(a, "geros", "ger");
        // f. gen. sg.
        CheckOneTerm(a, "geros", "ger");
        // f. gen. pl.
        CheckOneTerm(a, "gerų", "ger");
        // f. dat. sg.
        CheckOneTerm(a, "gerai", "ger");
        // f. dat. pl.
        CheckOneTerm(a, "geroms", "ger");
        // f. acc. sg.
        CheckOneTerm(a, "gerą", "ger");
        // f. acc. pl.
        CheckOneTerm(a, "geras", "ger");
        // f. ins. sg.
        CheckOneTerm(a, "gera", "ger");
        // f. ins. pl.
        CheckOneTerm(a, "geromis", "ger");
        // f. loc. sg.
        CheckOneTerm(a, "geroje", "ger");
        // f. loc. pl.
        CheckOneTerm(a, "gerose", "ger");
    }

    public virtual void TestAdjII()
    {
        // adj. decl II
        // m. nom. sing.
        CheckOneTerm(a, "gražus", "graž");
        // m. nom. pl.
        CheckOneTerm(a, "gražūs", "graž");
        // m. gen. sg.
        CheckOneTerm(a, "gražaus", "graž");
        // m. gen. pl.
        CheckOneTerm(a, "gražių", "graž");
        // m. dat. sg.
        CheckOneTerm(a, "gražiam", "graž");
        // m. dat. pl.
        CheckOneTerm(a, "gražiems", "graž");
        // m. acc. sg.
        CheckOneTerm(a, "gražų", "graž");
        // m. acc. pl.
        CheckOneTerm(a, "gražius", "graž");
        // m. ins. sg.
        CheckOneTerm(a, "gražiu", "graž");
        // m. ins. pl.
        CheckOneTerm(a, "gražiais", "graž");
        // m. loc. sg.
        CheckOneTerm(a, "gražiame", "graž");
        // m. loc. pl.
        CheckOneTerm(a, "gražiuose", "graž");
        // f. nom. sing.
        CheckOneTerm(a, "graži", "graž");
        // f. nom. pl.
        CheckOneTerm(a, "gražios", "graž");
        // f. gen. sg.
        CheckOneTerm(a, "gražios", "graž");
        // f. gen. pl.
        CheckOneTerm(a, "gražių", "graž");
        // f. dat. sg.
        CheckOneTerm(a, "gražiai", "graž");
        // f. dat. pl.
        CheckOneTerm(a, "gražioms", "graž");
        // f. acc. sg.
        CheckOneTerm(a, "gražią", "graž");
        // f. acc. pl.
        CheckOneTerm(a, "gražias", "graž");
        // f. ins. sg.
        CheckOneTerm(a, "gražia", "graž");
        // f. ins. pl.
        CheckOneTerm(a, "gražiomis", "graž");
        // f. loc. sg.
        CheckOneTerm(a, "gražioje", "graž");
        // f. loc. pl.
        CheckOneTerm(a, "gražiose", "graž");
    }

    public virtual void TestAdjIII()
    {
        // adj. decl III
        // m. nom. sing.
        CheckOneTerm(a, "vidutinis", "vidutin");
        // m. nom. pl.
        CheckOneTerm(a, "vidutiniai", "vidutin");
        // m. gen. sg.
        CheckOneTerm(a, "vidutinio", "vidutin");
        // m. gen. pl.
        CheckOneTerm(a, "vidutinių", "vidutin");
        // m. dat. sg.
        CheckOneTerm(a, "vidutiniam", "vidutin");
        // m. dat. pl.
        CheckOneTerm(a, "vidutiniams", "vidutin");
        // m. acc. sg.
        CheckOneTerm(a, "vidutinį", "vidutin");
        // m. acc. pl.
        CheckOneTerm(a, "vidutinius", "vidutin");
        // m. ins. sg.
        CheckOneTerm(a, "vidutiniu", "vidutin");
        // m. ins. pl.
        CheckOneTerm(a, "vidutiniais", "vidutin");
        // m. loc. sg.
        CheckOneTerm(a, "vidutiniame", "vidutin");
        // m. loc. pl.
        CheckOneTerm(a, "vidutiniuose", "vidutin");
        // f. nom. sing.
        CheckOneTerm(a, "vidutinė", "vidutin");
        // f. nom. pl.
        CheckOneTerm(a, "vidutinės", "vidutin");
        // f. gen. sg.
        CheckOneTerm(a, "vidutinės", "vidutin");
        // f. gen. pl.
        CheckOneTerm(a, "vidutinių", "vidutin");
        // f. dat. sg.
        CheckOneTerm(a, "vidutinei", "vidutin");
        // f. dat. pl.
        CheckOneTerm(a, "vidutinėms", "vidutin");
        // f. acc. sg.
        CheckOneTerm(a, "vidutinę", "vidutin");
        // f. acc. pl.
        CheckOneTerm(a, "vidutines", "vidutin");
        // f. ins. sg.
        CheckOneTerm(a, "vidutine", "vidutin");
        // f. ins. pl.
        CheckOneTerm(a, "vidutinėmis", "vidutin");
        // f. loc. sg.
        CheckOneTerm(a, "vidutinėje", "vidutin");
        // f. loc. pl.
        CheckOneTerm(a, "vidutinėse", "vidutin");
    }

    /// <summary>
    /// test some high frequency terms from corpora to look for anything crazy
    /// </summary>
    public virtual void TestHighFrequencyTerms()
    {
        CheckOneTerm(a, "ir", "ir");
        CheckOneTerm(a, "kad", "kad");
        CheckOneTerm(a, "į", "į");
        CheckOneTerm(a, "tai", "tai");
        CheckOneTerm(a, "su", "su");
        CheckOneTerm(a, "o", "o");
        CheckOneTerm(a, "iš", "iš");
        CheckOneTerm(a, "kaip", "kaip");
        CheckOneTerm(a, "bet", "bet");
        CheckOneTerm(a, "yra", "yr");
        CheckOneTerm(a, "buvo", "buv");
        CheckOneTerm(a, "tik", "tik");
        CheckOneTerm(a, "ne", "ne");
        CheckOneTerm(a, "taip", "taip");
        CheckOneTerm(a, "ar", "ar");
        CheckOneTerm(a, "dar", "dar");
        CheckOneTerm(a, "jau", "jau");
        CheckOneTerm(a, "savo", "sav");
        CheckOneTerm(a, "apie", "ap");
        CheckOneTerm(a, "kai", "kai");
        CheckOneTerm(a, "aš", "aš");
        CheckOneTerm(a, "per", "per");
        CheckOneTerm(a, "nuo", "nuo");
        CheckOneTerm(a, "po", "po");
        CheckOneTerm(a, "jis", "jis");
        CheckOneTerm(a, "kas", "kas");
        CheckOneTerm(a, "d", "d");
        CheckOneTerm(a, "labai", "lab");
        CheckOneTerm(a, "man", "man");
        CheckOneTerm(a, "dėl", "dėl");
        CheckOneTerm(a, "tačiau", "tat");
        CheckOneTerm(a, "nes", "nes");
        CheckOneTerm(a, "už", "už");
        CheckOneTerm(a, "to", "to");
        CheckOneTerm(a, "jo", "jo");
        CheckOneTerm(a, "iki", "ik");
        CheckOneTerm(a, "ką", "ką");
        CheckOneTerm(a, "mano", "man");
        CheckOneTerm(a, "metų", "met");
        CheckOneTerm(a, "nors", "nor");
        CheckOneTerm(a, "jei", "jei");
        CheckOneTerm(a, "bus", "bus");
        CheckOneTerm(a, "jų", "jų");
        CheckOneTerm(a, "čia", "čia");
        CheckOneTerm(a, "dabar", "dabar");
        CheckOneTerm(a, "Lietuvos", "Lietuv");
        CheckOneTerm(a, "net", "net");
        CheckOneTerm(a, "nei", "nei");
        CheckOneTerm(a, "gali", "gal");
        CheckOneTerm(a, "daug", "daug");
        CheckOneTerm(a, "prie", "prie");
        CheckOneTerm(a, "ji", "ji");
        CheckOneTerm(a, "jos", "jos");
        CheckOneTerm(a, "pat", "pat");
        CheckOneTerm(a, "jie", "jie");
        CheckOneTerm(a, "kur", "kur");
        CheckOneTerm(a, "gal", "gal");
        CheckOneTerm(a, "ant", "ant");
        CheckOneTerm(a, "tiek", "tiek");
        CheckOneTerm(a, "be", "be");
        CheckOneTerm(a, "būti", "būt");
        CheckOneTerm(a, "bei", "bei");
        CheckOneTerm(a, "daugiau", "daug");
        CheckOneTerm(a, "turi", "tur");
        CheckOneTerm(a, "prieš", "prieš");
        CheckOneTerm(a, "vis", "vis");
        CheckOneTerm(a, "būtų", "būt");
        CheckOneTerm(a, "jog", "jog");
        CheckOneTerm(a, "reikia", "reik");
        CheckOneTerm(a, "mūsų", "mūs");
        CheckOneTerm(a, "metu", "met");
        CheckOneTerm(a, "galima", "galim");
        CheckOneTerm(a, "nėra", "nėr");
        CheckOneTerm(a, "arba", "arb");
        CheckOneTerm(a, "mes", "mes");
        CheckOneTerm(a, "kurie", "kur");
        CheckOneTerm(a, "tikrai", "tikr");
        CheckOneTerm(a, "todėl", "tod");
        CheckOneTerm(a, "ten", "ten");
        CheckOneTerm(a, "šiandien", "šiandien");
        CheckOneTerm(a, "vienas", "vien");
        CheckOneTerm(a, "visi", "vis");
        CheckOneTerm(a, "kuris", "kur");
        CheckOneTerm(a, "tada", "tad");
        CheckOneTerm(a, "kiek", "kiek");
        CheckOneTerm(a, "tuo", "tuo");
        CheckOneTerm(a, "gerai", "ger");
        CheckOneTerm(a, "nieko", "niek");
        CheckOneTerm(a, "jį", "jį");
        CheckOneTerm(a, "kol", "kol");
        CheckOneTerm(a, "viskas", "visk");
        CheckOneTerm(a, "mane", "man");
        CheckOneTerm(a, "kartą", "kart");
        CheckOneTerm(a, "m", "m");
        CheckOneTerm(a, "tas", "tas");
        CheckOneTerm(a, "sakė", "sak");
        CheckOneTerm(a, "žmonių", "žmon");
        CheckOneTerm(a, "tu", "tu");
        CheckOneTerm(a, "dieną", "dien");
        CheckOneTerm(a, "žmonės", "žmon");
        CheckOneTerm(a, "metais", "met");
        CheckOneTerm(a, "vieną", "vien");
        CheckOneTerm(a, "vėl", "vėl");
        CheckOneTerm(a, "na", "na");
        CheckOneTerm(a, "tą", "tą");
        CheckOneTerm(a, "tiesiog", "tiesiog");
        CheckOneTerm(a, "toks", "tok");
        CheckOneTerm(a, "pats", "pat");
        CheckOneTerm(a, "ko", "ko");
        CheckOneTerm(a, "Lietuvoje", "Lietuv");
        CheckOneTerm(a, "pagal", "pagal");
        CheckOneTerm(a, "jeigu", "jeig");
        CheckOneTerm(a, "visai", "vis");
        CheckOneTerm(a, "viena", "vien");
        CheckOneTerm(a, "šį", "šį");
        CheckOneTerm(a, "metus", "met");
        CheckOneTerm(a, "jam", "jam");
        CheckOneTerm(a, "kodėl", "kod");
        CheckOneTerm(a, "litų", "lit");
        CheckOneTerm(a, "ją", "ją");
        CheckOneTerm(a, "kuri", "kur");
        CheckOneTerm(a, "darbo", "darb");
        CheckOneTerm(a, "tarp", "tarp");
        CheckOneTerm(a, "juk", "juk");
        CheckOneTerm(a, "laiko", "laik");
        CheckOneTerm(a, "juos", "juos");
        CheckOneTerm(a, "visą", "vis");
        CheckOneTerm(a, "kurios", "kur");
        CheckOneTerm(a, "tam", "tam");
        CheckOneTerm(a, "pas", "pas");
        CheckOneTerm(a, "viską", "visk");
        CheckOneTerm(a, "Europos", "Eur");
        CheckOneTerm(a, "atrodo", "atrod");
        CheckOneTerm(a, "tad", "tad");
        CheckOneTerm(a, "bent", "bent");
        CheckOneTerm(a, "kitų", "kit");
        CheckOneTerm(a, "šis", "šis");
        CheckOneTerm(a, "Vilniaus", "Viln");
        CheckOneTerm(a, "beveik", "bevei");
        CheckOneTerm(a, "proc", "proc");
        CheckOneTerm(a, "tokia", "tok");
        CheckOneTerm(a, "šiuo", "šiuo");
        CheckOneTerm(a, "du", "du");
        CheckOneTerm(a, "kartu", "kart");
        CheckOneTerm(a, "visada", "visad");
        CheckOneTerm(a, "kuo", "kuo");
    }
}
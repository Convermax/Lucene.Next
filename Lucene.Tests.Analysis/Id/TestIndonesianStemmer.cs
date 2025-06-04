using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Id;
public class TestIndonesianStemmer : BaseTokenStreamTestCase
{
    private Analyzer a, b;
    public override void SetUp()
    {
        base.SetUp();
        /* full stemming, no stopwords */
        a = new AnonymousAnalyzer();
        /* inflectional-only stemming */
        b = new AnonymousAnalyzer1();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(tokenizer, new IndonesianStemFilter(tokenizer));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(tokenizer, new IndonesianStemFilter(tokenizer, false));
        }
    }

    public override void TearDown()
    {
        IOUtils.Dispose(a, b);
        base.TearDown();
    }

    /// <summary>
    /// Some examples from the paper
    /// </summary>
    public virtual void TestExamples()
    {
        CheckOneTerm(a, "bukukah", "buku");
        CheckOneTerm(a, "adalah", "ada");
        CheckOneTerm(a, "bukupun", "buku");
        CheckOneTerm(a, "bukuku", "buku");
        CheckOneTerm(a, "bukumu", "buku");
        CheckOneTerm(a, "bukunya", "buku");
        CheckOneTerm(a, "mengukur", "ukur");
        CheckOneTerm(a, "menyapu", "sapu");
        CheckOneTerm(a, "menduga", "duga");
        CheckOneTerm(a, "menuduh", "uduh");
        CheckOneTerm(a, "membaca", "baca");
        CheckOneTerm(a, "merusak", "rusak");
        CheckOneTerm(a, "pengukur", "ukur");
        CheckOneTerm(a, "penyapu", "sapu");
        CheckOneTerm(a, "penduga", "duga");
        CheckOneTerm(a, "pembaca", "baca");
        CheckOneTerm(a, "diukur", "ukur");
        CheckOneTerm(a, "tersapu", "sapu");
        CheckOneTerm(a, "kekasih", "kasih");
        CheckOneTerm(a, "berlari", "lari");
        CheckOneTerm(a, "belajar", "ajar");
        CheckOneTerm(a, "bekerja", "kerja");
        CheckOneTerm(a, "perjelas", "jelas");
        CheckOneTerm(a, "pelajar", "ajar");
        CheckOneTerm(a, "pekerja", "kerja");
        CheckOneTerm(a, "tarikkan", "tarik");
        CheckOneTerm(a, "ambilkan", "ambil");
        CheckOneTerm(a, "mengambilkan", "ambil");
        CheckOneTerm(a, "makanan", "makan");
        CheckOneTerm(a, "janjian", "janji");
        CheckOneTerm(a, "perjanjian", "janji");
        CheckOneTerm(a, "tandai", "tanda");
        CheckOneTerm(a, "dapati", "dapat");
        CheckOneTerm(a, "mendapati", "dapat");
        CheckOneTerm(a, "pantai", "panta");
    }

    /// <summary>
    /// Some detailed analysis examples (that might not be the best)
    /// </summary>
    public virtual void TestIRExamples()
    {
        CheckOneTerm(a, "penyalahgunaan", "salahguna");
        CheckOneTerm(a, "menyalahgunakan", "salahguna");
        CheckOneTerm(a, "disalahgunakan", "salahguna");
        CheckOneTerm(a, "pertanggungjawaban", "tanggungjawab");
        CheckOneTerm(a, "mempertanggungjawabkan", "tanggungjawab");
        CheckOneTerm(a, "dipertanggungjawabkan", "tanggungjawab");
        CheckOneTerm(a, "pelaksanaan", "laksana");
        CheckOneTerm(a, "pelaksana", "laksana");
        CheckOneTerm(a, "melaksanakan", "laksana");
        CheckOneTerm(a, "dilaksanakan", "laksana");
        CheckOneTerm(a, "melibatkan", "libat");
        CheckOneTerm(a, "terlibat", "libat");
        CheckOneTerm(a, "penculikan", "culik");
        CheckOneTerm(a, "menculik", "culik");
        CheckOneTerm(a, "diculik", "culik");
        CheckOneTerm(a, "penculik", "culik");
        CheckOneTerm(a, "perubahan", "ubah");
        CheckOneTerm(a, "peledakan", "ledak");
        CheckOneTerm(a, "penanganan", "tangan");
        CheckOneTerm(a, "kepolisian", "polisi");
        CheckOneTerm(a, "kenaikan", "naik");
        CheckOneTerm(a, "bersenjata", "senjata");
        CheckOneTerm(a, "penyelewengan", "seleweng");
        CheckOneTerm(a, "kecelakaan", "celaka");
    }

    /// <summary>
    /// Test stemming only inflectional suffixes
    /// </summary>
    public virtual void TestInflectionalOnly()
    {
        CheckOneTerm(b, "bukunya", "buku");
        CheckOneTerm(b, "bukukah", "buku");
        CheckOneTerm(b, "bukunyakah", "buku");
        CheckOneTerm(b, "dibukukannya", "dibukukan");
    }

    public virtual void TestShouldntStem()
    {
        CheckOneTerm(a, "bersenjata", "senjata");
        CheckOneTerm(a, "bukukah", "buku");
        CheckOneTerm(a, "gigi", "gigi");
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer2();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new IndonesianStemFilter(tokenizer));
        }
    }
}
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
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

namespace Lucene.Analysis.De;
public class TestGermanAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new GermanAnalyzer();
        CheckOneTerm(a, "Tisch", "tisch");
        CheckOneTerm(a, "Tische", "tisch");
        CheckOneTerm(a, "Tischen", "tisch");
        a.Dispose();
    }

    public virtual void TestWithKeywordAttribute()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("fischen");
        Tokenizer @in = new LetterTokenizer();
        @in.SetReader(new System.IO.StringReader("Fischen Trinken"));
        GermanStemFilter filter = new GermanStemFilter(new SetKeywordMarkerFilter(new LowerCaseFilter(@in), set));
        AssertTokenStreamContents(filter, new string[] { "fischen", "trink" });
    }

    public virtual void TestStemExclusionTable()
    {
        GermanAnalyzer a = new GermanAnalyzer(CharArraySet.EMPTY_SET, new CharArraySet(AsSet("tischen"), false));
        CheckOneTerm(a, "tischen", "tischen");
        a.Dispose();
    }

    /// <summary>
    /// test some features of the new snowball filter these only pass with LATEST, not if you use
    /// o.a.l.a.de.GermanStemmer
    /// </summary>
    public virtual void TestGermanSpecials()
    {
        GermanAnalyzer a = new GermanAnalyzer();
        // a/o/u + e is equivalent to the umlaut form
        CheckOneTerm(a, "Schaltflächen", "schaltflach");
        CheckOneTerm(a, "Schaltflaechen", "schaltflach");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        GermanAnalyzer a = new GermanAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}
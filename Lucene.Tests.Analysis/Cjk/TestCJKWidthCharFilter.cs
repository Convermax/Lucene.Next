using Lucene.Analysis;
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

namespace Lucene.Analysis.Cjk;
public class TestCJKWidthCharFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Full-width ASCII forms normalized to half-width (basic latin)
    /// </summary>
    public virtual void TestFullWidthASCII()
    {
        CharFilter reader = new CJKWidthCharFilter(new System.IO.StringReader("Ｔｅｓｔ １２３４"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "Test", "1234" }, new int[] { 0, 5 }, new int[] { 4, 9 }, 9);
    }

    /// <summary>
    /// Half-width katakana forms normalized to standard katakana. A bit trickier in some cases, since
    /// half-width forms are decomposed and voice marks need to be recombined with a preceding base
    /// form.
    /// </summary>
    public virtual void TestHalfWidthKana()
    {
        CharFilter reader = new CJKWidthCharFilter(new System.IO.StringReader("ｶﾀｶﾅ"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "カタカナ" }, new int[] { 0 }, new int[] { 4 }, 4);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ｳﾞｨｯﾂ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ヴィッツ" }, new int[] { 0 }, new int[] { 5 }, 5);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ﾊﾟﾅｿﾆｯｸ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "パナソニック" }, new int[] { 0 }, new int[] { 7 }, 7);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ｳﾞｨｯﾂ ﾊﾟﾅｿﾆｯｸ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ヴィッツ", "パナソニック" }, new int[] { 0, 6 }, new int[] { 5, 13 }, 13);
    }

    /// <summary>
    /// Input may contain orphan voiced marks that cannot be combined with the previous character.
    /// </summary>
    public virtual void TestOrphanVoiceMark()
    {
        CharFilter reader = new CJKWidthCharFilter(new System.IO.StringReader("ｱﾞｨｯﾂ"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ア゙ィッツ" }, new int[] { 0 }, new int[] { 5 }, 5);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ﾞｨｯﾂ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "゙ィッツ" }, new int[] { 0 }, new int[] { 4 }, 4);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ｱﾟﾅｿﾆｯｸ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ア゚ナソニック" }, new int[] { 0 }, new int[] { 7 }, 7);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ﾟﾅｿﾆｯｸ"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "゚ナソニック" }, new int[] { 0 }, new int[] { 6 }, 6);
    }

    public virtual void TestComplexInput()
    {
        CharFilter reader = new CJKWidthCharFilter(new System.IO.StringReader("Ｔｅst １２34"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "Test", "1234" }, new int[] { 0, 5 }, new int[] { 4, 9 }, 9);
        reader = new CJKWidthCharFilter(new System.IO.StringReader("ｶﾀカナ ｳﾞｨッツ ﾊﾟﾅｿニック"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "カタカナ", "ヴィッツ", "パナソニック" }, new int[] { 0, 5, 11 }, new int[] { 4, 10, 18 }, 18);
    }

    public virtual void TestEmptyInput()
    {
        CharFilter reader = new CJKWidthCharFilter(new System.IO.StringReader(""));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { });
    }

    public virtual void TestRandom()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        int numRounds = RANDOM_MULTIPLIER * 1000;
        CheckRandomData(Random(), analyzer, numRounds);
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        protected override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new CJKWidthCharFilter(reader);
        }
    }
}
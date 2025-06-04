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

namespace Lucene.Analysis.Miscellaneous;
public class TestHyphenatedWordsFilter : BaseTokenStreamTestCase
{
    public virtual void TestHyphenatedWords()
    {
        string input = "ecologi-\r\ncal devel-\r\n\r\nop compre-\thensive-hands-on and ecologi-\ncal";
        // first test
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "ecological", "develop", "comprehensive-hands-on", "and", "ecological" });
    }

    /// <summary>
    /// Test that HyphenatedWordsFilter behaves correctly with a final hyphen
    /// </summary>
    public virtual void TestHyphenAtEnd()
    {
        string input = "ecologi-\r\ncal devel-\r\n\r\nop compre-\thensive-hands-on and ecology-";
        // first test
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "ecological", "develop", "comprehensive-hands-on", "and", "ecology-" });
    }

    public virtual void TestOffsets()
    {
        string input = "abc- def geh 1234- 5678-";
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "abcdef", "geh", "12345678-" }, new int[] { 0, 9, 13 }, new int[] { 8, 12, 24 });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomString()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new HyphenatedWordsFilter(tokenizer));
        }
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
            return new TokenStreamComponents(tokenizer, new HyphenatedWordsFilter(tokenizer));
        }
    }
}
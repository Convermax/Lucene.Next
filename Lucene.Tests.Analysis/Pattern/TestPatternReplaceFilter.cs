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

namespace Lucene.Analysis.Pattern;
public class TestPatternReplaceFilter : BaseTokenStreamTestCase
{
    public virtual void TestReplaceAll()
    {
        string input = "aabfooaabfooabfoob ab caaaaaaaaab";
        TokenStream ts = new PatternReplaceFilter(WhitespaceMockTokenizer(input), Pattern.Compile("a*b"), "-", true);
        AssertTokenStreamContents(ts, new string[] { "-foo-foo-foo-", "-", "c-" });
    }

    public virtual void TestReplaceFirst()
    {
        string input = "aabfooaabfooabfoob ab caaaaaaaaab";
        TokenStream ts = new PatternReplaceFilter(WhitespaceMockTokenizer(input), Pattern.Compile("a*b"), "-", false);
        AssertTokenStreamContents(ts, new string[] { "-fooaabfooabfoob", "-", "c-" });
    }

    public virtual void TestStripFirst()
    {
        string input = "aabfooaabfooabfoob ab caaaaaaaaab";
        TokenStream ts = new PatternReplaceFilter(WhitespaceMockTokenizer(input), Pattern.Compile("a*b"), null, false);
        AssertTokenStreamContents(ts, new string[] { "fooaabfooabfoob", "", "c" });
    }

    public virtual void TestStripAll()
    {
        string input = "aabfooaabfooabfoob ab caaaaaaaaab";
        TokenStream ts = new PatternReplaceFilter(WhitespaceMockTokenizer(input), Pattern.Compile("a*b"), null, true);
        AssertTokenStreamContents(ts, new string[] { "foofoofoo", "", "c" });
    }

    public virtual void TestReplaceAllWithBackRef()
    {
        string input = "aabfooaabfooabfoob ab caaaaaaaaab";
        TokenStream ts = new PatternReplaceFilter(WhitespaceMockTokenizer(input), Pattern.Compile("(a*)b"), "$1\\$", true);
        AssertTokenStreamContents(ts, new string[] { "aa$fooaa$fooa$foo$", "a$", "caaaaaaaaa$" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
        Analyzer b = new AnonymousAnalyzer1();
        CheckRandomData(Random(), b, 200 * RANDOM_MULTIPLIER);
        b.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream filter = new PatternReplaceFilter(tokenizer, Pattern.Compile("a"), "b", false);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream filter = new PatternReplaceFilter(tokenizer, Pattern.Compile("a"), "b", true);
            return new TokenStreamComponents(tokenizer, filter);
        }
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
            return new TokenStreamComponents(tokenizer, new PatternReplaceFilter(tokenizer, Pattern.Compile("a"), "b", true));
        }
    }
}
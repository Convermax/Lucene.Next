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

namespace Lucene.Analysis.Reverse;
public class TestReverseStringFilter : BaseTokenStreamTestCase
{
    public virtual void TestFilter()
    {
        // 1-4 length string
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(new System.IO.StringReader("Do have a nice day"));
        ReverseStringFilter filter = new ReverseStringFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "oD", "evah", "a", "ecin", "yad" });
    }

    public virtual void TestFilterWithMark()
    {
        // 1-4 length string
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(new System.IO.StringReader("Do have a nice day"));
        ReverseStringFilter filter = new ReverseStringFilter(stream, '\u0001');
        AssertTokenStreamContents(filter, new string[] { "\u0001oD", "\u0001evah", "\u0001a", "\u0001ecin", "\u0001yad" });
    }

    public virtual void TestReverseString()
    {
        AssertEquals("A", ReverseStringFilter.Reverse("A"));
        AssertEquals("BA", ReverseStringFilter.Reverse("AB"));
        AssertEquals("CBA", ReverseStringFilter.Reverse("ABC"));
    }

    public virtual void TestReverseChar()
    {
        char[] buffer = new[]
        {
            'A',
            'B',
            'C',
            'D',
            'E',
            'F'
        };
        ReverseStringFilter.Reverse(buffer, 2, 3);
        AssertEquals("ABEDCF", new string (buffer));
    }

    public virtual void TestReverseSupplementary()
    {
        // supplementary at end
        AssertEquals("𩬅艱鍟䇹愯瀛", ReverseStringFilter.Reverse("瀛愯䇹鍟艱𩬅"));
        // supplementary at end - 1
        AssertEquals("a𩬅艱鍟䇹愯瀛", ReverseStringFilter.Reverse("瀛愯䇹鍟艱𩬅a"));
        // supplementary at start
        AssertEquals("fedcba𩬅", ReverseStringFilter.Reverse("𩬅abcdef"));
        // supplementary at start + 1
        AssertEquals("fedcba𩬅z", ReverseStringFilter.Reverse("z𩬅abcdef"));
        // supplementary medial
        AssertEquals("gfe𩬅dcba", ReverseStringFilter.Reverse("abcd𩬅efg"));
    }

    public virtual void TestReverseSupplementaryChar()
    {
        // supplementary at end
        char[] buffer = "abc瀛愯䇹鍟艱𩬅".ToCharArray();
        ReverseStringFilter.Reverse(buffer, 3, 7);
        AssertEquals("abc𩬅艱鍟䇹愯瀛", new string (buffer));
        // supplementary at end - 1
        buffer = "abc瀛愯䇹鍟艱𩬅d".ToCharArray();
        ReverseStringFilter.Reverse(buffer, 3, 8);
        AssertEquals("abcd𩬅艱鍟䇹愯瀛", new string (buffer));
        // supplementary at start
        buffer = "abc𩬅瀛愯䇹鍟艱".ToCharArray();
        ReverseStringFilter.Reverse(buffer, 3, 7);
        AssertEquals("abc艱鍟䇹愯瀛𩬅", new string (buffer));
        // supplementary at start + 1
        buffer = "abcd𩬅瀛愯䇹鍟艱".ToCharArray();
        ReverseStringFilter.Reverse(buffer, 3, 8);
        AssertEquals("abc艱鍟䇹愯瀛𩬅d", new string (buffer));
        // supplementary medial
        buffer = "abc瀛愯𩬅def".ToCharArray();
        ReverseStringFilter.Reverse(buffer, 3, 7);
        AssertEquals("abcfed𩬅愯瀛", new string (buffer));
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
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
            return new TokenStreamComponents(tokenizer, new ReverseStringFilter(tokenizer));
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
            return new TokenStreamComponents(tokenizer, new ReverseStringFilter(tokenizer));
        }
    }
}
using static Lucene.Analysis.Path.ReversePathHierarchyTokenizer;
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

namespace Lucene.Analysis.Path;
public class TestReversePathHierarchyTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestBasicReverse()
    {
        string path = "/a/b/c";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/a/b/c", "a/b/c", "b/c", "c" }, new int[] { 0, 1, 3, 5 }, new int[] { 6, 6, 6, 6 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestEndOfDelimiterReverse()
    {
        string path = "/a/b/c/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/a/b/c/", "a/b/c/", "b/c/", "c/" }, new int[] { 0, 1, 3, 5 }, new int[] { 7, 7, 7, 7 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharReverse()
    {
        string path = "a/b/c";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a/b/c", "b/c", "c" }, new int[] { 0, 2, 4 }, new int[] { 5, 5, 5 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharEndOfDelimiterReverse()
    {
        string path = "a/b/c/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a/b/c/", "b/c/", "c/" }, new int[] { 0, 2, 4 }, new int[] { 6, 6, 6 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestOnlyDelimiterReverse()
    {
        string path = "/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/" }, new int[] { 0 }, new int[] { 1 }, new int[] { 1 }, path.Length());
    }

    public virtual void TestOnlyDelimitersReverse()
    {
        string path = "//";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "//", "/" }, new int[] { 0, 1 }, new int[] { 2, 2 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestEndOfDelimiterReverseSkip()
    {
        string path = "/a/b/c/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        new System.IO.StringReader(path);
        AssertTokenStreamContents(t, new string[] { "/a/b/", "a/b/", "b/" }, new int[] { 0, 1, 3 }, new int[] { 5, 5, 5 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharReverseSkip()
    {
        string path = "a/b/c";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a/b/", "b/" }, new int[] { 0, 2 }, new int[] { 4, 4 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharEndOfDelimiterReverseSkip()
    {
        string path = "a/b/c/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a/b/", "b/" }, new int[] { 0, 2 }, new int[] { 4, 4 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestOnlyDelimiterReverseSkip()
    {
        string path = "/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { }, new int[] { }, new int[] { }, new int[] { }, path.Length());
    }

    public virtual void TestOnlyDelimitersReverseSkip()
    {
        string path = "//";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/" }, new int[] { 0 }, new int[] { 1 }, new int[] { 1 }, path.Length());
    }

    public virtual void TestReverseSkip2()
    {
        string path = "/a/b/c/";
        ReversePathHierarchyTokenizer t = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 2);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/a/", "a/" }, new int[] { 0, 1 }, new int[] { 3, 3 }, new int[] { 1, 1 }, path.Length());
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        // TODO: properly support positionLengthAttribute
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER, 20, false, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Random random = Random();
        Analyzer a = new AnonymousAnalyzer1();
        // TODO: properly support positionLengthAttribute
        CheckRandomData(random, a, 100 * RANDOM_MULTIPLIER, 1027, false, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new ReversePathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    private readonly Analyzer analyzer = new AnonymousAnalyzer2();
    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new ReversePathHierarchyTokenizer();
            return new TokenStreamComponents(tokenizer);
        }
    }

    public virtual void TestTokenizerViaAnalyzerOutput()
    {
        AssertAnalyzesTo(analyzer, "a/b/c", new string[] { "a/b/c", "b/c", "c" });
        AssertAnalyzesTo(analyzer, "a/b/c/", new string[] { "a/b/c/", "b/c/", "c/" });
        AssertAnalyzesTo(analyzer, "/a/b/c", new string[] { "/a/b/c", "a/b/c", "b/c", "c" });
        AssertAnalyzesTo(analyzer, "/a/b/c/", new string[] { "/a/b/c/", "a/b/c/", "b/c/", "c/" });
    }
}
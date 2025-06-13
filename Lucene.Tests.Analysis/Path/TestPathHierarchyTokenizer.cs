using static Lucene.Analysis.Path.PathHierarchyTokenizer;
using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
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
public class TestPathHierarchyTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestBasic()
    {
        string path = "/a/b/c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/a", "/a/b", "/a/b/c" }, new int[] { 0, 0, 0 }, new int[] { 2, 4, 6 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestEndOfDelimiter()
    {
        string path = "/a/b/c/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/a", "/a/b", "/a/b/c", "/a/b/c/" }, new int[] { 0, 0, 0, 0 }, new int[] { 2, 4, 6, 7 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfChar()
    {
        string path = "a/b/c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a", "a/b", "a/b/c" }, new int[] { 0, 0, 0 }, new int[] { 1, 3, 5 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharEndOfDelimiter()
    {
        string path = "a/b/c/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "a", "a/b", "a/b/c", "a/b/c/" }, new int[] { 0, 0, 0, 0 }, new int[] { 1, 3, 5, 6 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestOnlyDelimiter()
    {
        string path = "/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/" }, new int[] { 0 }, new int[] { 1 }, new int[] { 1 }, path.Length());
    }

    public virtual void TestOnlyDelimiters()
    {
        string path = "//";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/", "//" }, new int[] { 0, 0 }, new int[] { 1, 2 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestReplace()
    {
        string path = "/a/b/c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), '/', '\\', DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "\\a", "\\a\\b", "\\a\\b\\c" }, new int[] { 0, 0, 0 }, new int[] { 2, 4, 6 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestWindowsPath()
    {
        string path = "c:\\a\\b\\c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), '\\', '\\', DEFAULT_SKIP);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "c:", "c:\\a", "c:\\a\\b", "c:\\a\\b\\c" }, new int[] { 0, 0, 0, 0 }, new int[] { 2, 4, 6, 8 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestNormalizeWinDelimToLinuxDelim()
    {
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("\\", "/");
        NormalizeCharMap normMap = builder.Build();
        string path = "c:\\a\\b\\c";
        System.IO.TextReader cs = new MappingCharFilter(normMap, new System.IO.StringReader(path));
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
        t.SetReader(cs);
        AssertTokenStreamContents(t, new string[] { "c:", "c:/a", "c:/a/b", "c:/a/b/c" }, new int[] { 0, 0, 0, 0 }, new int[] { 2, 4, 6, 8 }, new int[] { 1, 1, 1, 1 }, path.Length());
    }

    public virtual void TestBasicSkip()
    {
        string path = "/a/b/c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/b", "/b/c" }, new int[] { 2, 2 }, new int[] { 4, 6 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestEndOfDelimiterSkip()
    {
        string path = "/a/b/c/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/b", "/b/c", "/b/c/" }, new int[] { 2, 2, 2 }, new int[] { 4, 6, 7 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharSkip()
    {
        string path = "a/b/c";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/b", "/b/c" }, new int[] { 1, 1 }, new int[] { 3, 5 }, new int[] { 1, 1 }, path.Length());
    }

    public virtual void TestStartOfCharEndOfDelimiterSkip()
    {
        string path = "a/b/c/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/b", "/b/c", "/b/c/" }, new int[] { 1, 1, 1 }, new int[] { 3, 5, 6 }, new int[] { 1, 1, 1 }, path.Length());
    }

    public virtual void TestOnlyDelimiterSkip()
    {
        string path = "/";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { }, new int[] { }, new int[] { }, new int[] { }, path.Length());
    }

    public virtual void TestOnlyDelimitersSkip()
    {
        string path = "//";
        PathHierarchyTokenizer t = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, 1);
        t.SetReader(new System.IO.StringReader(path));
        AssertTokenStreamContents(t, new string[] { "/" }, new int[] { 1 }, new int[] { 2 }, new int[] { 1 }, path.Length());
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
            Tokenizer tokenizer = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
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
            Tokenizer tokenizer = new PathHierarchyTokenizer(NewAttributeFactory(), DEFAULT_DELIMITER, DEFAULT_DELIMITER, DEFAULT_SKIP);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    private readonly Analyzer analyzer = new AnonymousAnalyzer2();
    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new PathHierarchyTokenizer();
            return new TokenStreamComponents(tokenizer);
        }
    }

    public virtual void TestTokenizerViaAnalyzerOutput()
    {
        AssertAnalyzesTo(analyzer, "a/b/c", new string[] { "a", "a/b", "a/b/c" });
        AssertAnalyzesTo(analyzer, "a/b/c/", new string[] { "a", "a/b", "a/b/c", "a/b/c/" });
        AssertAnalyzesTo(analyzer, "/a/b/c", new string[] { "/a", "/a/b", "/a/b/c" });
        AssertAnalyzesTo(analyzer, "/a/b/c/", new string[] { "/a", "/a/b", "/a/b/c", "/a/b/c/" });
    }
}
using Lucene.Analysis;
using Lucene.Analysis.En;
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

namespace Lucene.Analysis.Synonym;
[Obsolete("Obsolete")]
public class TestSolrSynonymParser : BaseSynonymParserTestCase
{
    /// <summary>
    /// Tests some simple examples from the solr wiki
    /// </summary>
    public virtual void TestSimple()
    {
        string testFile = "i-pod, ipod, ipoooood\n" + "foo => foo bar\n" + "foo => baz\n" + "this test, that testing";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        analyzer = new AnonymousAnalyzer(map);
        AssertAnalyzesTo(analyzer, "ball", new string[] { "ball" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "i-pod", new string[] { "i-pod", "ipod", "ipoooood" }, new int[] { 1, 0, 0 });
        AssertAnalyzesTo(analyzer, "foo", new string[] { "foo", "baz", "bar" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(analyzer, "this test", new string[] { "this", "that", "test", "testing" }, new int[] { 1, 0, 1, 0 });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer(SynonymMap map)
        {
            this.map = map;
        }
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidDoubleMap()
    {
        string testFile = "a => b => c";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            parser.Parse(new System.IO.StringReader(testFile));
        }));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidAnalyzesToNothingOutput()
    {
        string testFile = "a => 1";
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, false);
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            parser.Parse(new System.IO.StringReader(testFile));
        }));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidAnalyzesToNothingInput()
    {
        string testFile = "1 => a";
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, false);
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            parser.Parse(new System.IO.StringReader(testFile));
        }));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidPositionsInput()
    {
        string testFile = "testola => the test";
        Analyzer analyzer = new EnglishAnalyzer();
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            parser.Parse(new System.IO.StringReader(testFile));
        }));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidPositionsOutput()
    {
        string testFile = "the test => testola";
        Analyzer analyzer = new EnglishAnalyzer();
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            parser.Parse(new System.IO.StringReader(testFile));
        }));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with some escaped syntax chars
    /// </summary>
    public virtual void TestEscapedStuff()
    {
        string testFile = "a\\=>a => b\\=>b\n" + "a\\,a => b\\,b";
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false);
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        analyzer = new AnonymousAnalyzer1(map);
        AssertAnalyzesTo(analyzer, "ball", new string[] { "ball" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "a=>a", new string[] { "b=>b" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "a,a", new string[] { "b,b" }, new int[] { 1 });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, false));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer1(SynonymMap map)
        {
            this.map = map;
        }
    }

    /// <summary>
    /// Verify type of token and positionLength after analyzer.
    /// </summary>
    public virtual void TestPositionLengthAndTypeSimple()
    {
        string testFile = "spider man, spiderman";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        analyzer = new AnonymousAnalyzer2(map);
        AssertAnalyzesToPositions(analyzer, "spider man", new string[] { "spider", "spiderman", "man" }, new string[] { "word", "SYNONYM", "word" }, new int[] { 1, 0, 1 }, new int[] { 1, 2, 1 });
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer2(SynonymMap map)
        {
            this.map = map;
        }
    }

    /// <summary>
    /// Verify type of original token is "word", others are Synonym.
    /// </summary>
    public virtual void TestTypes()
    {
        string testFile = "woods, wood, forest";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        analyzer = new AnonymousAnalyzer3(map);
        AssertAnalyzesTo(analyzer, "lost in the forest", new string[] { "lost", "in", "the", "forest", "woods", "wood" }, new string[] { "word", "word", "word", "word", "SYNONYM", "SYNONYM" });
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer3(SynonymMap map)
        {
            this.map = map;
        }
    }

    /// <summary>
    /// Test parsing of simple examples.
    /// </summary>
    public virtual void TestParseSimple()
    {
        string testFile = "spider man, spiderman\n" + "usa,united states,u s a,united states of america\n" + "mystyped, mistyped => mistyped\n" + "foo => foo bar\n" + "foo => baz";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        AssertEntryEquals(map, "spiderman", true, "spider man");
        AssertEntryEquals(map, "spider man", true, "spiderman");
        AssertEntryEquals(map, "usa", true, new string[] { "united states", "u s a", "united states of america" });
        AssertEntryEquals(map, "united states", true, new string[] { "usa", "u s a", "united states of america" });
        AssertEntryEquals(map, "u s a", true, new string[] { "usa", "united states", "united states of america" });
        AssertEntryEquals(map, "united states of america", true, new string[] { "usa", "u s a", "united states" });
        AssertEntryEquals(map, "mistyped", false, "mistyped");
        AssertEntryEquals(map, "mystyped", false, "mistyped");
        AssertEntryEquals(map, "foo", false, new string[] { "foo bar", "baz" });
        AssertEntryAbsent(map, "baz");
        AssertEntryAbsent(map, "bar");
    }
}
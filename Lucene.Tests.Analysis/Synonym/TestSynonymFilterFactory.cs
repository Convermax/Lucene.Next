using Lucene.Analysis;
using Lucene.Analysis.Cjk;
using Lucene.Analysis.Pattern;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Synonym;
[Obsolete("Obsolete")]
public class TestSynonymFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// checks for synonyms of "GB" in synonyms.txt
    /// </summary>
    private void CheckSolrSynonyms(TokenFilterFactory factory)
    {
        System.IO.TextReader reader = new System.IO.StringReader("GB");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = factory.Create(stream);
        AssertTrue(stream is SynonymFilter);
        AssertTokenStreamContents(stream, new string[] { "GB", "gib", "gigabyte", "gigabytes" }, new int[] { 1, 0, 0, 0 });
    }

    /// <summary>
    /// checks for synonyms of "second" in synonyms-wordnet.txt
    /// </summary>
    private void CheckWordnetSynonyms(TokenFilterFactory factory)
    {
        System.IO.TextReader reader = new System.IO.StringReader("second");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = factory.Create(stream);
        AssertTrue(stream is SynonymFilter);
        AssertTokenStreamContents(stream, new string[] { "second", "2nd", "two" }, new int[] { 1, 0, 0 });
    }

    /// <summary>
    /// test that we can parse and use the solr syn file
    /// </summary>
    public virtual void TestSynonyms()
    {
        CheckSolrSynonyms(TokenFilterFactory("Synonym", "synonyms", "synonyms.txt"));
    }

    /// <summary>
    /// if the synonyms are completely empty, test that we still analyze correctly
    /// </summary>
    public virtual void TestEmptySynonyms()
    {
        System.IO.TextReader reader = new System.IO.StringReader("GB");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Synonym", Version.LATEST, new StringMockResourceLoader(""), "synonyms", "synonyms.txt").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "GB" });
    }

    public virtual void TestFormat()
    {
        CheckSolrSynonyms(TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "format", "solr"));
        CheckWordnetSynonyms(TokenFilterFactory("Synonym", "synonyms", "synonyms-wordnet.txt", "format", "wordnet"));
        // explicit class should work the same as the "solr" alias
        CheckSolrSynonyms(TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "format", typeof(SolrSynonymParser).GetName()));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that analyzer and tokenizerFactory is both specified
    /// </summary>
    public virtual void TestAnalyzer()
    {
        string analyzer = typeof(CJKAnalyzer).GetName();
        string tokenizerFactory = typeof(PatternTokenizerFactory).GetName();
        TokenFilterFactory factory = null;
        factory = TokenFilterFactory("Synonym", "synonyms", "synonyms2.txt", "analyzer", analyzer);
        AssertNotNull(factory);
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "analyzer", analyzer, "tokenizerFactory", tokenizerFactory);
        }));
        AssertTrue(expected.GetMessage().Contains("Analyzer and TokenizerFactory can't be specified both"));
    }

    internal static readonly string TOK_SYN_ARG_VAL = "argument";
    internal static readonly string TOK_FOO_ARG_VAL = "foofoofoo";
    /// <summary>
    /// Test that we can parse TokenierFactory's arguments
    /// </summary>
    public virtual void TestTokenizerFactoryArguments()
    {
        string clazz = typeof(PatternTokenizerFactory).GetName();
        TokenFilterFactory factory = null;
        // simple arg form
        factory = TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "tokenizerFactory", clazz, "pattern", "(.*)", "group", "0");
        AssertNotNull(factory);
        // prefix
        factory = TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "tokenizerFactory", clazz, "tokenizerFactory.pattern", "(.*)", "tokenizerFactory.group", "0");
        AssertNotNull(factory);
        // sanity check that sub-PatternTokenizerFactory fails w/o pattern
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "tokenizerFactory", clazz);
        }));
        // sanity check that sub-PatternTokenizerFactory fails on unexpected
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            TokenFilterFactory("Synonym", "synonyms", "synonyms.txt", "tokenizerFactory", clazz, "tokenizerFactory.pattern", "(.*)", "tokenizerFactory.bogusbogusbogus", "bogus", "tokenizerFactory.group", "0");
        }));
    }
}
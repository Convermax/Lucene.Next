using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Analysis.Classic;
public class TestClassicAnalyzer : BaseTokenStreamTestCase
{
    private Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new ClassicAnalyzer();
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    public virtual void TestMaxTermLength()
    {
        ClassicAnalyzer sa = new ClassicAnalyzer();
        sa.SetMaxTokenLength(5);
        AssertAnalyzesTo(sa, "ab cd toolong xy z", new string[] { "ab", "cd", "xy", "z" });
        sa.Dispose();
    }

    public virtual void TestMaxTermLength2()
    {
        ClassicAnalyzer sa = new ClassicAnalyzer();
        AssertAnalyzesTo(sa, "ab cd toolong xy z", new string[] { "ab", "cd", "toolong", "xy", "z" });
        sa.SetMaxTokenLength(5);
        AssertAnalyzesTo(sa, "ab cd toolong xy z", new string[] { "ab", "cd", "xy", "z" }, new int[] { 1, 1, 2, 1 });
        sa.Dispose();
    }

    public virtual void TestMaxTermLength3()
    {
        char[] chars = new char[255];
        for (int i = 0; i < 255; i++)
            chars[i] = 'a';
        string longTerm = new string (chars, 0, 255);
        AssertAnalyzesTo(a, "ab cd " + longTerm + " xy z", new string[] { "ab", "cd", longTerm, "xy", "z" });
        AssertAnalyzesTo(a, "ab cd " + longTerm + "a xy z", new string[] { "ab", "cd", "xy", "z" });
    }

    public virtual void TestAlphanumeric()
    {
        // alphanumeric tokens
        AssertAnalyzesTo(a, "B2B", new string[] { "b2b" });
        AssertAnalyzesTo(a, "2B", new string[] { "2b" });
    }

    public virtual void TestUnderscores()
    {
        // underscores are delimiters, but not in email addresses (below)
        AssertAnalyzesTo(a, "word_having_underscore", new string[] { "word", "having", "underscore" });
        AssertAnalyzesTo(a, "word_with_underscore_and_stopwords", new string[] { "word", "underscore", "stopwords" });
    }

    public virtual void TestDelimiters()
    {
        // other delimiters: "-", "/", ","
        AssertAnalyzesTo(a, "some-dashed-phrase", new string[] { "some", "dashed", "phrase" });
        AssertAnalyzesTo(a, "dogs,chase,cats", new string[] { "dogs", "chase", "cats" });
        AssertAnalyzesTo(a, "ac/dc", new string[] { "ac", "dc" });
    }

    public virtual void TestApostrophes()
    {
        // internal apostrophes: O'Reilly, you're, O'Reilly's
        // possessives are actually removed by StardardFilter, not the tokenizer
        AssertAnalyzesTo(a, "O'Reilly", new string[] { "o'reilly" });
        AssertAnalyzesTo(a, "you're", new string[] { "you're" });
        AssertAnalyzesTo(a, "she's", new string[] { "she" });
        AssertAnalyzesTo(a, "Jim's", new string[] { "jim" });
        AssertAnalyzesTo(a, "don't", new string[] { "don't" });
        AssertAnalyzesTo(a, "O'Reilly's", new string[] { "o'reilly" });
    }

    public virtual void TestTSADash()
    {
        // t and s had been stopwords in Lucene <= 2.0, which made it impossible
        // to correctly search for these terms:
        AssertAnalyzesTo(a, "s-class", new string[] { "s", "class" });
        AssertAnalyzesTo(a, "t-com", new string[] { "t", "com" });
        // 'a' is still a stopword:
        AssertAnalyzesTo(a, "a-class", new string[] { "class" });
    }

    public virtual void TestCompanyNames()
    {
        // company names
        AssertAnalyzesTo(a, "AT&T", new string[] { "at&t" });
        AssertAnalyzesTo(a, "Excite@Home", new string[] { "excite@home" });
    }

    // should not throw NPE
    public virtual void TestLucene1140()
    {
        ClassicAnalyzer analyzer = new ClassicAnalyzer();
        AssertAnalyzesTo(analyzer, "www.nutch.org.", new string[] { "www.nutch.org" }, new string[] { "<HOST>" });
        analyzer.Dispose();
    }

    public virtual void TestDomainNames()
    {
        // Current lucene should not show the bug
        ClassicAnalyzer a2 = new ClassicAnalyzer();
        // domain names
        AssertAnalyzesTo(a2, "www.nutch.org", new string[] { "www.nutch.org" });
        // Notice the trailing .  See https://issues.apache.org/jira/browse/LUCENE-1068.
        // the following should be recognized as HOST:
        AssertAnalyzesTo(a2, "www.nutch.org.", new string[] { "www.nutch.org" }, new string[] { "<HOST>" });
        // 2.3 should show the bug. But, alas, it's obsolete, we don't support it.
        // a2 = new ClassicAnalyzer(org.apache.lucene.util.Version.LUCENE_23);
        // assertAnalyzesTo(a2, "www.nutch.org.", new String[]{ "wwwnutchorg" }, new String[] {
        // "<ACRONYM>" });
        // 2.4 should not show the bug. But, alas, it's also obsolete,
        // so we check latest released (Robert's gonna break this on 4.0 soon :) )
        a2.Dispose();
        a2 = new ClassicAnalyzer();
        AssertAnalyzesTo(a2, "www.nutch.org.", new string[] { "www.nutch.org" }, new string[] { "<HOST>" });
        a2.Dispose();
    }

    public virtual void TestEMailAddresses()
    {
        // email addresses, possibly with underscores, periods, etc
        AssertAnalyzesTo(a, "test@example.com", new string[] { "test@example.com" });
        AssertAnalyzesTo(a, "first.lastname@example.com", new string[] { "first.lastname@example.com" });
        AssertAnalyzesTo(a, "first_lastname@example.com", new string[] { "first_lastname@example.com" });
    }

    public virtual void TestNumeric()
    {
        // floating point, serial, model numbers, ip addresses, etc.
        // every other segment must have at least one digit
        AssertAnalyzesTo(a, "21.35", new string[] { "21.35" });
        AssertAnalyzesTo(a, "R2D2 C3PO", new string[] { "r2d2", "c3po" });
        AssertAnalyzesTo(a, "216.239.63.104", new string[] { "216.239.63.104" });
        AssertAnalyzesTo(a, "1-2-3", new string[] { "1-2-3" });
        AssertAnalyzesTo(a, "a1-b2-c3", new string[] { "a1-b2-c3" });
        AssertAnalyzesTo(a, "a1-b-c3", new string[] { "a1-b-c3" });
    }

    public virtual void TestTextWithNumbers()
    {
        // numbers
        AssertAnalyzesTo(a, "David has 5000 bones", new string[] { "david", "has", "5000", "bones" });
    }

    public virtual void TestVariousText()
    {
        // various
        AssertAnalyzesTo(a, "C embedded developers wanted", new string[] { "c", "embedded", "developers", "wanted" });
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "foo      bar .  FOO <> BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "\"QUOTED\" word", new string[] { "quoted", "word" });
    }

    public virtual void TestAcronyms()
    {
        // acronyms have their dots stripped
        AssertAnalyzesTo(a, "U.S.A.", new string[] { "usa" });
    }

    public virtual void TestCPlusPlusHash()
    {
        // It would be nice to change the grammar in StandardTokenizer.jj to make "C#" and "C++" end up
        // as tokens.
        AssertAnalyzesTo(a, "C++", new string[] { "c" });
        AssertAnalyzesTo(a, "C#", new string[] { "c" });
    }

    public virtual void TestKorean()
    {
        // Korean words
        AssertAnalyzesTo(a, "안녕하세요 한글입니다", new string[] { "안녕하세요", "한글입니다" });
    }

    public virtual void TestComplianceFileName()
    {
        AssertAnalyzesTo(a, "2004.jpg", new string[] { "2004.jpg" }, new string[] { "<HOST>" });
    }

    public virtual void TestComplianceNumericIncorrect()
    {
        AssertAnalyzesTo(a, "62.46", new string[] { "62.46" }, new string[] { "<HOST>" });
    }

    public virtual void TestComplianceNumericLong()
    {
        AssertAnalyzesTo(a, "978-0-94045043-1", new string[] { "978-0-94045043-1" }, new string[] { "<NUM>" });
    }

    public virtual void TestComplianceNumericFile()
    {
        AssertAnalyzesTo(a, "78academyawards/rules/rule02.html", new string[] { "78academyawards/rules/rule02.html" }, new string[] { "<NUM>" });
    }

    public virtual void TestComplianceNumericWithUnderscores()
    {
        AssertAnalyzesTo(a, "2006-03-11t082958z_01_ban130523_rtridst_0_ozabs", new string[] { "2006-03-11t082958z_01_ban130523_rtridst_0_ozabs" }, new string[] { "<NUM>" });
    }

    public virtual void TestComplianceNumericWithDash()
    {
        AssertAnalyzesTo(a, "mid-20th", new string[] { "mid-20th" }, new string[] { "<NUM>" });
    }

    public virtual void TestComplianceManyTokens()
    {
        AssertAnalyzesTo(a, "/money.cnn.com/magazines/fortune/fortune_archive/2007/03/19/8402357/index.htm " + "safari-0-sheikh-zayed-grand-mosque.jpg", new string[] { "money.cnn.com", "magazines", "fortune", "fortune", "archive/2007/03/19/8402357", "index.htm", "safari-0-sheikh", "zayed", "grand", "mosque.jpg" }, new string[] { "<HOST>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<NUM>", "<HOST>", "<NUM>", "<ALPHANUM>", "<ALPHANUM>", "<HOST>" });
    }

    public virtual void TestJava14BWCompatibility()
    {
        ClassicAnalyzer sa = new ClassicAnalyzer();
        AssertAnalyzesTo(sa, "testˆtest", new string[] { "test", "test" });
        sa.Dispose();
    }

    /// <summary>
    /// Make sure we skip wicked long terms.
    /// </summary>
    public virtual void TestWickedLongTerm()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Analyzer analyzer = new ClassicAnalyzer();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        char[] chars = new char[IndexWriter.MAX_TERM_LENGTH];
        DummyArrays.Fill(chars, 'x');
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string bigTerm = new string (chars);
        // This produces a too-long term:
        string contents = "abc xyz x" + bigTerm + " another term";
        doc.Add(new TextField("content", contents, Field.Store.NO));
        writer.AddDocument(doc);
        // Make sure we can add another normal document
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", "abc bbb ccc", Field.Store.NO));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        // Make sure all terms < max size were indexed
        AssertEquals(2, reader.DocFreq(new Term("content", "abc")));
        AssertEquals(1, reader.DocFreq(new Term("content", "bbb")));
        AssertEquals(1, reader.DocFreq(new Term("content", "term")));
        AssertEquals(1, reader.DocFreq(new Term("content", "another")));
        // Make sure position is still incremented when
        // massive term is skipped:
        PostingsEnum tps = MultiTerms.GetTermPostingsEnum(reader, "content", new BytesRef("another"));
        AssertTrue(tps.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, tps.Freq());
        AssertEquals(3, tps.NextPosition());
        // Make sure the doc that has the massive term is in
        // the index:
        AssertEquals("document with wicked long term should is not in the index!", 2, reader.NumDocs());
        reader.Dispose();
        // Make sure we can add a document with exactly the
        // maximum length term, and search on that term:
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("content", bigTerm, Field.Store.NO));
        ClassicAnalyzer sa = new ClassicAnalyzer();
        sa.SetMaxTokenLength(100000);
        writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(sa));
        writer.AddDocument(doc);
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.DocFreq(new Term("content", bigTerm)));
        reader.Dispose();
        dir.Dispose();
        analyzer.Dispose();
        sa.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new ClassicAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Analyzer analyzer = new ClassicAnalyzer();
        CheckRandomData(Random(), analyzer, 10 * RANDOM_MULTIPLIER, 8192);
        analyzer.Dispose();
    }
}
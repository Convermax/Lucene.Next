using Lucene.Analysis;
using Lucene.Analysis.Synonym;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestConcatenateGraphFilter : BaseTokenStreamTestCase
{
    private static readonly char SEP_LABEL = (char)(ConcatenateGraphFilter.SEP_LABEL);
    [Test]
    public virtual void TestBasic()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        string input = "mykeyword";
        tokenStream.SetReader(new System.IO.StringReader(input));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenStream);
        AssertTokenStreamContents(stream, new string[] { input }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestWithNoPreserveSep()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        string input = "mykeyword another keyword";
        tokenStream.SetReader(new System.IO.StringReader(input));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenStream, null, false, 100);
        AssertTokenStreamContents(stream, new string[] { "mykeywordanotherkeyword" }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestWithMultipleTokens()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        string input = "mykeyword another keyword";
        tokenStream.SetReader(new System.IO.StringReader(input));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenStream);
        CharsRefBuilder builder = new CharsRefBuilder();
        builder.Append("mykeyword");
        builder.Append(SEP_LABEL);
        builder.Append("another");
        builder.Append(SEP_LABEL);
        builder.Append("keyword");
        AssertTokenStreamContents(stream, new string[] { builder.ToCharsRef().ToString() }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestWithSynonym()
    {
        SynonymMap.Builder builder = new SynonymMap.Builder(true);
        builder.Add(new CharsRef("mykeyword"), new CharsRef("mysynonym"), true);
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokenizer.SetReader(new System.IO.StringReader("mykeyword"));
        SynonymFilter filter = new SynonymFilter(tokenizer, builder.Build(), true);
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(filter);
        AssertTokenStreamContents(stream, new string[] { "mykeyword", "mysynonym" }, null, null, new int[] { 1, 0 });
    }

    [Test]
    public virtual void TestWithSynonyms()
    {
        SynonymMap.Builder builder = new SynonymMap.Builder(true);
        builder.Add(new CharsRef("mykeyword"), new CharsRef("mysynonym"), true);
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        string input = "mykeyword another keyword";
        tokenStream.SetReader(new System.IO.StringReader(input));
        SynonymFilter filter = new SynonymFilter(tokenStream, builder.Build(), true);
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(filter, SEP_LABEL, false, 100);
        string[] expectedOutputs = new string[2];
        CharsRefBuilder expectedOutput = new CharsRefBuilder();
        expectedOutput.Append("mykeyword");
        expectedOutput.Append(SEP_LABEL);
        expectedOutput.Append("another");
        expectedOutput.Append(SEP_LABEL);
        expectedOutput.Append("keyword");
        expectedOutputs[0] = expectedOutput.ToCharsRef().ToString();
        expectedOutput.Clear();
        expectedOutput.Append("mysynonym");
        expectedOutput.Append(SEP_LABEL);
        expectedOutput.Append("another");
        expectedOutput.Append(SEP_LABEL);
        expectedOutput.Append("keyword");
        expectedOutputs[1] = expectedOutput.ToCharsRef().ToString();
        AssertTokenStreamContents(stream, expectedOutputs, null, null, new int[] { 1, 0 });
    }

    [Test]
    public virtual void TestWithStopword()
    {
        foreach (bool preservePosInc in new bool[]
        {
            true,
            false
        }

        )
        {
            Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            // LUCENE-8344 add "a"
            string input = "a mykeyword a keyword";
            tokenStream.SetReader(new System.IO.StringReader(input));
            TokenFilter tokenFilter = new StopFilter(tokenStream, StopFilter.MakeStopSet("a"));
            ConcatenateGraphFilter concatStream = new ConcatenateGraphFilter(tokenFilter, SEP_LABEL, preservePosInc, 10);
            CharsRefBuilder builder = new CharsRefBuilder();
            if (preservePosInc)
            {
                builder.Append(SEP_LABEL);
            }

            builder.Append("mykeyword");
            builder.Append(SEP_LABEL);
            if (preservePosInc)
            {
                builder.Append(SEP_LABEL);
            }

            builder.Append("keyword");
            //      if (preservePosInc) { LUCENE-8344 uncomment
            //        builder.append(SEP_LABEL);
            //      }
            AssertTokenStreamContents(concatStream, new string[] { builder.ToCharsRef().ToString() });
        }
    }

    [Test]
    public virtual void TestValidNumberOfExpansions()
    {
        SynonymMap.Builder builder = new SynonymMap.Builder(true);
        for (int i = 0; i < 256; i++)
        {
            builder.Add(new CharsRef("" + (i + 1)), new CharsRef("" + (1000 + (i + 1))), true);
        }

        StringBuilder valueBuilder = new StringBuilder();
        for (int i = 0; i < 8; i++)
        {
            valueBuilder.Append(i + 1);
            valueBuilder.Append(" ");
        }

        MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokenizer.SetReader(new System.IO.StringReader(valueBuilder.ToString()));
        SynonymFilter filter = new SynonymFilter(tokenizer, builder.Build(), true);
        int count;
        using (ConcatenateGraphFilter stream = new ConcatenateGraphFilter(filter))
        {
            stream.Reset();
            ConcatenateGraphFilter.BytesRefBuilderTermAttribute attr = stream.AddAttribute(typeof(ConcatenateGraphFilter.BytesRefBuilderTermAttribute));
            count = 0;
            while (stream.IncrementToken())
            {
                count++;
                AssertNotNull(attr.GetBytesRef());
                AssertTrue(attr.GetBytesRef().length > 0);
            }
        }

        AssertEquals(count, 256);
    }

    public virtual void TestEmpty()
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer("");
        ConcatenateGraphFilter filter = new ConcatenateGraphFilter(tokenizer);
        AssertTokenStreamContents(filter, new string[0]);
    }

    [Test]
    public virtual void TestSeparator()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.SIMPLE, true);
        string input = "...mykeyword.another.keyword.";
        tokenStream.SetReader(new System.IO.StringReader(input));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenStream, ' ', false, 100); // not \u001F
        AssertTokenStreamContents(stream, new string[] { "mykeyword another keyword" }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestSeparatorWithStopWords()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        string input = "A B C D E F J H";
        tokenStream.SetReader(new System.IO.StringReader(input));
        TokenStream tokenFilter = new StopFilter(tokenStream, StopFilter.MakeStopSet("A", "D", "E", "J"));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenFilter, '-', false, 100);
        AssertTokenStreamContents(stream, new string[] { "B-C-F-H" }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestSeparatorWithStopWordsAndPreservePositionIncrements()
    {
        Tokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        string input = "A B C D E F J H";
        tokenStream.SetReader(new System.IO.StringReader(input));
        TokenStream tokenFilter = new StopFilter(tokenStream, StopFilter.MakeStopSet("A", "D", "E", "J"));
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(tokenFilter, '-', true, 100);
        AssertTokenStreamContents(stream, new string[] { "-B-C---F--H" }, null, null, new int[] { 1 });
    }

    [Test]
    public virtual void TestSeparatorWithSynonyms()
    {
        SynonymMap.Builder builder = new SynonymMap.Builder(true);
        builder.Add(new CharsRef("mykeyword"), new CharsRef("mysynonym"), true);
        builder.Add(new CharsRef("mykeyword"), new CharsRef("three words synonym"), true);
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        string input = " mykeyword another keyword   ";
        tokenizer.SetReader(new System.IO.StringReader(input));
        SynonymGraphFilter filter = new SynonymGraphFilter(tokenizer, builder.Build(), true);
        ConcatenateGraphFilter stream = new ConcatenateGraphFilter(filter, '-', false, 100);
        AssertTokenStreamContents(stream, new string[] { "mykeyword-another-keyword", "mysynonym-another-keyword", "three words synonym-another-keyword" }, null, null, new int[] { 1, 0, 0 });
    }
}
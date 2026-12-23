using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis;
public class TestStopFilter : BaseTokenStreamTestCase
{
    private static readonly int MAX_NUMBER_OF_TOKENS = 50;
    public virtual void TestExactCase()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Now is The Time");
        CharArraySet stopWords = new CharArraySet(AsSet("is", "the", "Time"), false);
        MockTokenizer @in = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        @in.SetReader(reader);
        TokenStream stream = new StopFilter(@in, stopWords);
        AssertTokenStreamContents(stream, new string[] { "Now", "The" });
    }

    public virtual void DoTestStopFilter()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Now is The Time");
        string[] stopWords = new string[]
        {
            "is",
            "the",
            "Time"
        };
        CharArraySet stopSet = StopFilter.MakeStopSet(stopWords);
        MockTokenizer @in = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        @in.SetReader(reader);
        TokenStream stream = new StopFilter(@in, stopSet);
        AssertTokenStreamContents(stream, new string[] { "Now", "The" });
    }

    private static void LogStopwords(string name, ICollection<string> stopwords)
    {
        Log(String.Format(Locale.ROOT, "stopword list [{0}]: {1}", name, stopwords.IsEmpty() ? "Empty" : stopwords.ToString()));
    }

    /// <summary>
    /// Randomly generate a document and a list of stopwords to apply
    /// </summary>
    /// <param name = "numberOfTokens">max number of tokens in the document</param>
    /// <param name = "sb">will contain the text at the end of the method</param>
    /// <param name = "stopwords">will contain the list of the stopwords at the end of the method</param>
    /// <param name = "stopwordPositions">will contain the position of the stopwords at the end of the method</param>
    private static void GenerateTestSetWithStopwordsAndStopwordPositions(int numberOfTokens, StringBuilder sb, IList<string> stopwords, IList<int> stopwordPositions)
    {
        Random rand = Random();
        for (int i = 0; i < numberOfTokens; i++)
        {
            string token = English.IntToEnglish(i).Trim();
            sb.Append(token).Append(' ');
            if (i == 0 || rand.NextBoolean())
            {
                // with probability 0.5 will tell if this is a stopword or
                // no - adding always the first token to make sure that the
                // list of stopwords is not empty;
                stopwords.Add(token);
                stopwordPositions.Add(i);
            }
        }

        Log("Number of tokens : " + numberOfTokens);
        Log("Document : " + sb.ToString());
        LogStopwords("Stopwords", stopwords);
    }

    /// <summary>
    /// Check that the positions of the terms in a document keep into account the fact that some of the
    /// words were filtered by the StopwordFilter
    /// </summary>
    public virtual void TestTokenPositionWithStopwordFilter()
    {
        // at least 1 token
        int numberOfTokens = Random().NextInt(MAX_NUMBER_OF_TOKENS - 1) + 1;
        StringBuilder sb = new StringBuilder();
        IList<string> stopwords = new List<string>(numberOfTokens);
        IList<int> stopwordPositions = new List<int>(numberOfTokens);
        GenerateTestSetWithStopwordsAndStopwordPositions(numberOfTokens, sb, stopwords, stopwordPositions);
        CharArraySet stopSet = StopFilter.MakeStopSet(stopwords);
        LogStopwords("All stopwords", stopwords);
        // with increments
        System.IO.StringReader reader = new System.IO.StringReader(sb.ToString());
        MockTokenizer @in = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        @in.SetReader(reader);
        StopFilter stopfilter = new StopFilter(@in, stopSet);
        DoTestStopwordsPositions(stopfilter, stopwordPositions, numberOfTokens);
    }

    /// <summary>
    /// Check that the positions of the terms in a document keep into account the fact that some of the
    /// words were filtered by two StopwordFilters concatenated together.
    /// </summary>
    public virtual void TestTokenPositionsWithConcatenatedStopwordFilters()
    {
        // at least 1 token
        int numberOfTokens = Random().NextInt(MAX_NUMBER_OF_TOKENS - 1) + 1;
        StringBuilder sb = new StringBuilder();
        IList<string> stopwords = new List<string>(numberOfTokens);
        IList<int> stopwordPositions = new List<int>();
        GenerateTestSetWithStopwordsAndStopwordPositions(numberOfTokens, sb, stopwords, stopwordPositions);
        // we want to make sure that concatenating two list of stopwords
        // produce the same results of using one unique list of stopwords.
        // So we first generate a list of stopwords:
        // e.g.: [a, b, c, d, e]
        // and then we split the list in two disjoint partitions
        // e.g. [a, c, e] [b, d]
        int partition = Random().NextInt(stopwords.Count);
        Collections.Shuffle(stopwords, Random());
        IList<string> stopwordsRandomPartition = stopwords.SubList(0, partition);
        HashSet<string> stopwordsRemaining = new HashSet<string>(stopwords);
        stopwordsRemaining.RemoveAll(stopwordsRandomPartition); // remove the first partition from all the stopwords
        CharArraySet firstStopSet = StopFilter.MakeStopSet(stopwordsRandomPartition);
        LogStopwords("Stopwords-first", stopwordsRandomPartition);
        CharArraySet secondStopSet = StopFilter.MakeStopSet(new List<string>(stopwordsRemaining), false);
        LogStopwords("Stopwords-second", stopwordsRemaining);
        System.IO.TextReader reader = new System.IO.StringReader(sb.ToString());
        MockTokenizer in1 = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        in1.SetReader(reader);
        // Here we create a stopFilter with the stopwords in the first partition and then we
        // concatenate it with the stopFilter created with the stopwords in the second partition
        // first part of the set
        StopFilter stopFilter = new StopFilter(in1, firstStopSet);
        StopFilter concatenatedStopFilter = new StopFilter(stopFilter, secondStopSet); // two stop filters concatenated!
        // ... and finally we check that the positions of the filtered tokens matched using the
        // concatenated
        // stopFilters match the positions of the filtered tokens using the unique original list of
        // stopwords
        DoTestStopwordsPositions(concatenatedStopFilter, stopwordPositions, numberOfTokens);
    }

    // LUCENE-3849: make sure after .end() we see the "ending" posInc
    public virtual void TestEndStopword()
    {
        CharArraySet stopSet = StopFilter.MakeStopSet("of");
        MockTokenizer @in = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        @in.SetReader(new System.IO.StringReader("test of"));
        StopFilter stopfilter = new StopFilter(@in, stopSet);
        AssertTokenStreamContents(stopfilter, new string[] { "test" }, new int[] { 0 }, new int[] { 4 }, null, new int[] { 1 }, null, 7, 1, null, true, null);
    }

    private void DoTestStopwordsPositions(StopFilter stopfilter, IList<int> stopwordPositions, int numberOfTokens)
    {
        CharTermAttribute termAtt = stopfilter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        stopfilter.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        stopfilter.Reset();
        Log("Test stopwords positions:");
        for (int i = 0; i < numberOfTokens; i++)
        {
            if (stopwordPositions.Contains(i))
            {
                // if i is in stopwordPosition it is a stopword and we skip this position
                continue;
            }

            AssertTrue(stopfilter.IncrementToken());
            Log(String.Format(Locale.ROOT, "token {0}: {1}", i, termAtt.ToString()));
            string token = English.IntToEnglish(i).Trim();
            AssertEquals(String.Format(Locale.ROOT, "expecting token {0} to be {1}", i, token), token, termAtt.ToString());
        }

        AssertFalse(stopfilter.IncrementToken());
        stopfilter.End();
        stopfilter.Dispose();
        Log("----------");
    }

    // print debug info depending on VERBOSE
    private static void Log(string s)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println(s);
        }
    }
}
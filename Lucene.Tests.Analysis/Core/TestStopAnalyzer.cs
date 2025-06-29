using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Core;
public class TestStopAnalyzer : BaseTokenStreamTestCase
{
    private StopAnalyzer stop;
    private HashSet<object> inValidTokens = new HashSet<object>();
    public override void SetUp()
    {
        base.SetUp();
        IEnumerator<object> it = EnglishAnalyzer.ENGLISH_STOP_WORDS_SET.GetEnumerator();
        while (it.MoveNext())
        {
            inValidTokens.Add(it.Current);
        }

        stop = new StopAnalyzer(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET);
    }

    public override void Dispose()
    {
        stop.Dispose();
        base.Dispose();
    }

    public virtual void TestDefaults()
    {
        AssertTrue(stop != null);
        using (TokenStream stream = stop.TokenStream("test", "This is a test of the english stop analyzer"))
        {
            AssertTrue(stream != null);
            CharTermAttribute termAtt = stream.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            stream.Reset();
            while (stream.IncrementToken())
            {
                AssertFalse(inValidTokens.Contains(termAtt.ToString()));
            }

            stream.End();
        }
    }

    public virtual void TestStopList()
    {
        CharArraySet stopWordsSet = new CharArraySet(AsSet("good", "test", "analyzer"), false);
        StopAnalyzer newStop = new StopAnalyzer(stopWordsSet);
        using (TokenStream stream = newStop.TokenStream("test", "This is a good test of the english stop analyzer"))
        {
            AssertNotNull(stream);
            CharTermAttribute termAtt = stream.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            stream.Reset();
            while (stream.IncrementToken())
            {
                string text = termAtt.ToString();
                AssertFalse(stopWordsSet.Contains(text));
            }

            stream.End();
        }

        newStop.Dispose();
    }

    public virtual void TestStopListPositions()
    {
        CharArraySet stopWordsSet = new CharArraySet(AsSet("good", "test", "analyzer"), false);
        StopAnalyzer newStop = new StopAnalyzer(stopWordsSet);
        string s = "This is a good test of the english stop analyzer with positions";
        int[] expectedIncr = new[]
        {
            1,
            1,
            1,
            3,
            1,
            1,
            1,
            2,
            1
        };
        using (TokenStream stream = newStop.TokenStream("test", s))
        {
            AssertNotNull(stream);
            int i = 0;
            CharTermAttribute termAtt = stream.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            PositionIncrementAttribute posIncrAtt = stream.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            stream.Reset();
            while (stream.IncrementToken())
            {
                string text = termAtt.ToString();
                AssertFalse(stopWordsSet.Contains(text));
                AssertEquals(expectedIncr[i++], posIncrAtt.GetPositionIncrement());
            }

            stream.End();
        }

        newStop.Dispose();
    }
}
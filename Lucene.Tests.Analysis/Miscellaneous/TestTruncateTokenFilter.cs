using Lucene.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestTruncateTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestLegacyTruncating()
    {
        TokenStream stream = WhitespaceMockTokenizer("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234567 1234😃5");
        stream = TruncateTokenFilter.TruncateAfterChars(stream, 5);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "12345", "1234" + "😃".CharAt(0) });
    }

    public virtual void TestCodePointTruncating()
    {
        TokenStream stream = WhitespaceMockTokenizer("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234😃5 1 😃 😃12345 😃😃 😃😃😃 😃😃😃😃 😃😃😃😃😃 😃😃😃😃😃😃");
        stream = TruncateTokenFilter.TruncateAfterCodePoints(stream, 5);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "1234😃", "1", "😃", "😃1234", "😃😃", "😃😃😃", "😃😃😃😃", "😃😃😃😃😃", "😃😃😃😃😃" });
    }

    public virtual void TestRandom()
    {
        var rnd = Random();
        for (int i = 0; i < 50 * RANDOM_MULTIPLIER; i++)
        {
            var truncateLength = rnd.NextInt(5) + 1;
            string text = TestUtil.RandomAnalysisString(rnd, 200, false);
            TokenStream ts1 = WhitespaceMockTokenizer(text);
            CharTermAttribute termAtt1 = ts1.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            TokenStream ts2 = TruncateTokenFilter.TruncateAfterCodePoints(WhitespaceMockTokenizer(text), truncateLength);
            CharTermAttribute termAtt2 = ts2.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            ts1.Reset();
            ts2.Reset();
            while (ts2.IncrementToken())
            {
                AssertTrue(ts1.IncrementToken());
                int len1 = Character.CodePointCount(termAtt1, 0, termAtt1.Length);
                int len2 = Character.CodePointCount(termAtt2, 0, termAtt2.Length);
                if (len1 <= truncateLength)
                {
                    AssertEquals(len1, len2);
                    AssertEquals(termAtt1.ToString(), termAtt2.ToString());
                }
                else
                {
                    AssertEquals(truncateLength, len2);
                    AssertTrue(termAtt1.ToString().StartsWith(termAtt2.ToString(), StringComparison.Ordinal));
                }
            }

            AssertFalse(ts1.IncrementToken());
            ts1.End();
            ts2.End();
            ts1.Dispose();
            ts2.Dispose();
        }
    }

    public virtual void TestStressRandom()
    {
        var rnd = Random();
        var truncateLength = rnd.NextInt(5) + 1;
        Analyzer a = new AnonymousAnalyzer(truncateLength);
        CheckRandomData(rnd, a, 20 * RANDOM_MULTIPLIER, truncateLength * 2);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, TruncateTokenFilter.TruncateAfterCodePoints(tokenizer, truncateLength));
        }

        private readonly int truncateLength;
        public AnonymousAnalyzer(int truncateLength)
        {
            this.truncateLength = truncateLength;
        }
    }

    public virtual void TestLegacyNonPositiveLength()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            TruncateTokenFilter.TruncateAfterChars(WhitespaceMockTokenizer("param must be a positive number"), -48);
        }));
    }

    public virtual void TestNonPositiveLength()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            TruncateTokenFilter.TruncateAfterCodePoints(WhitespaceMockTokenizer("param must be a positive number"), -48);
        }));
    }
}
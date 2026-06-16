using Lucene.Analysis;
using Lucene.Analysis.Core;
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
public class TestCodepointCountFilter : BaseTokenStreamTestCase
{
    public virtual void TestFilterWithPosIncr()
    {
        TokenStream stream = WhitespaceMockTokenizer("short toolong evenmuchlongertext a ab toolong foo");
        CodepointCountFilter filter = new CodepointCountFilter(stream, 2, 6);
        AssertTokenStreamContents(filter, new string[] { "short", "ab", "foo" }, new int[] { 1, 4, 2 });
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new CodepointCountFilter(tokenizer, 0, 5));
        }
    }

    public virtual void TestRandomStrings()
    {
        for (int i = 0; i < 10000; i++)
        {
            string text = TestUtil.RandomUnicodeString(Random(), 100);
            int min = TestUtil.NextInt(Random(), 0, 100);
            int max = TestUtil.NextInt(Random(), 0, 100);
            int count = text.CodePointCount(0, text.Length());
            if (min > max)
            {
                int temp = min;
                min = max;
                max = temp;
            }

            bool expected = count >= min && count <= max;
            TokenStream stream = new KeywordTokenizer();
            ((Tokenizer)(stream)).SetReader(new System.IO.StringReader(text));
            stream = new CodepointCountFilter(stream, min, max);
            stream.Reset();
            AssertEquals(expected, stream.IncrementToken());
            stream.End();
            stream.Dispose();
        }
    }

    /// <summary>
    /// checking the validity of constructor arguments
    /// </summary>
    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new CodepointCountFilter(WhitespaceMockTokenizer("accept only valid arguments"), 4, 1);
        }));
    }
}
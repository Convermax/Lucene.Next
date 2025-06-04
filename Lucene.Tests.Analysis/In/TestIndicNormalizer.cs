using Lucene.Analysis;
using Lucene.Analysis.Core;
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

namespace Lucene.Analysis.In;
public class TestIndicNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test some basic normalization
    /// </summary>
    public virtual void TestBasics()
    {
        Check("अाॅअाॅ", "ऑऑ");
        Check("अाॆअाॆ", "ऒऒ");
        Check("अाेअाे", "ओओ");
        Check("अाैअाै", "औऔ");
        Check("अाअा", "आआ");
        Check("अाैर", "और");
        // khanda-ta
        Check("ত্‍", "ৎ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader(input));
        TokenFilter tf = new IndicNormalizationFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { output });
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
            return new TokenStreamComponents(tokenizer, new IndicNormalizationFilter(tokenizer));
        }
    }
}
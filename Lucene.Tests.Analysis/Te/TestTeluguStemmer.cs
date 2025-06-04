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

namespace Lucene.Analysis.Te;
public class TestTeluguStemmer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test plural forms
    /// </summary>
    public virtual void TestPlurals()
    {
        Check("వస్తువులు", "వస్తువు");
        Check("పన్నులు", "పన్ను");
    }

    /// <summary>
    /// Test some verb forms
    /// </summary>
    public virtual void TestVerbs()
    {
        Check("చేపిస్తున్నది", "చేపిస్తున్న");
        Check("చేపిస్తున్నడు", "చేపిస్తున్న");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new TeluguStemFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new TeluguStemFilter(tokenizer));
        }
    }
}
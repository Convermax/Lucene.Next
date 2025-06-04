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
public class TestTeluguNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Long matras should be shortened.
    /// </summary>
    public virtual void TestMatra()
    {
        Check("పదాలూ", "పదాలు");
        Check("అబ్బాయీ", "అబ్బాయి");
    }

    public virtual void TestVowels()
    {
        // removal of visarga (ః)
        Check("ఃౌైాిు", "ౌైాిు");
        // vowel shortening
        Check("ఔఐఆఈఊ", "ఓఏఅఇఉ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new TeluguNormalizationFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new TeluguNormalizationFilter(tokenizer));
        }
    }
}
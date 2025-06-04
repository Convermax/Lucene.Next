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

namespace Lucene.Analysis.Bn;
public class TestBengaliStemmer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Testing few verbal words
    /// </summary>
    public virtual void TestVerbsInShadhuForm()
    {
        Check("করেছিলাম", "কর");
        Check("করিতেছিলে", "কর");
        Check("খাইতাম", "খাই");
        Check("যাইবে", "যা");
    }

    public virtual void TestVerbsInCholitoForm()
    {
        Check("করছিলাম", "কর");
        Check("করছিলে", "কর");
        Check("করতাম", "কর");
        Check("যাব", "যা");
        Check("যাবে", "যা");
        Check("করি", "কর");
        Check("করো", "কর");
    }

    public virtual void TestNouns()
    {
        Check("মেয়েরা", "মে");
        Check("মেয়েদেরকে", "মে");
        Check("মেয়েদের", "মে");
        Check("একটি", "এক");
        Check("মানুষগুলি", "মানুষ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new BengaliStemFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new BengaliStemFilter(tokenizer));
        }
    }
}
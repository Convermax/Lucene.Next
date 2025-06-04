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

namespace Lucene.Analysis.Tr;
public class TestTurkishLowerCaseFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test composed forms
    /// </summary>
    public virtual void TestTurkishLowerCaseFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("İSTANBUL İZMİR ISPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "istanbul", "izmir", "ısparta" });
    }

    /// <summary>
    /// Test decomposed forms
    /// </summary>
    public virtual void TestDecomposed()
    {
        TokenStream stream = WhitespaceMockTokenizer("İSTANBUL İZMİR ISPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "istanbul", "izmir", "ısparta" });
    }

    /// <summary>
    /// Test decomposed forms with additional accents In this example, U+0049 + U+0316 + U+0307 is
    /// canonically equivalent to U+0130 + U+0316, and is lowercased the same way.
    /// </summary>
    public virtual void TestDecomposed2()
    {
        TokenStream stream = WhitespaceMockTokenizer("İ̖STANBUL İZMİR I̖SPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "i̖stanbul", "izmir", "ı̖sparta" });
    }

    public virtual void TestDecomposed3()
    {
        TokenStream stream = WhitespaceMockTokenizer("İ");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "i" });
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
            return new TokenStreamComponents(tokenizer, new TurkishLowerCaseFilter(tokenizer));
        }
    }
}
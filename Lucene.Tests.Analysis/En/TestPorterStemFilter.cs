using static Lucene.Tests.Analysis.VocabularyAssert;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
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
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.En;
public class TestPorterStemFilter : BaseTokenStreamTestCase
{
    private Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(t, new PorterStemFilter(t));
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Run the stemmer against all strings in voc.txt The output should be the same as the string in
    /// output.txt
    /// </summary>
    public virtual void DoTestPorterStemFilter()
    {
        AssertVocabulary(a, GetDataPath("porterTestData.zip"), "voc.txt", "output.txt");
    }

    public virtual void TestWithKeywordAttribute()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("yourselves");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("yourselves yours"));
        TokenStream filter = new PorterStemFilter(new SetKeywordMarkerFilter(tokenizer, set));
        AssertTokenStreamContents(filter, new string[] { "yourselves", "your" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new PorterStemFilter(tokenizer));
        }
    }
}
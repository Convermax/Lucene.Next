using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Fr;
using Lucene.Analysis.Standard;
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

namespace Lucene.Analysis.Util;
public class TestElision : BaseTokenStreamTestCase
{
    public virtual void DoTestElision()
    {
        string test = "Plop, juste pour voir l'embrouille avec O'brian. M'enfin.";
        Tokenizer tokenizer = new StandardTokenizer(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader(test));
        CharArraySet articles = new CharArraySet(AsSet("l", "M"), false);
        TokenFilter filter = new ElisionFilter(tokenizer, articles);
        IList<string> tas = Filter(filter);
        AssertEquals("embrouille", tas[4]);
        AssertEquals("O'brian", tas[6]);
        AssertEquals("enfin", tas[7]);
    }

    private IList<string> Filter(TokenFilter filter)
    {
        IList<string> tas = new List<string>();
        CharTermAttribute termAtt = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        filter.Reset();
        while (filter.IncrementToken())
        {
            tas.Add(termAtt.ToString());
        }

        filter.End();
        filter.Dispose();
        return tas;
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new ElisionFilter(tokenizer, FrenchAnalyzer.DEFAULT_ARTICLES));
        }
    }
}
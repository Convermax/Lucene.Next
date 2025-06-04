using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Snowball;
public class TestSnowball : BaseTokenStreamTestCase
{
    public virtual void TestEnglish()
    {
        Analyzer a = new AnonymousAnalyzer();
        AssertAnalyzesTo(a, "he abhorred accents", new string[] { "he", "abhor", "accent" });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, new SnowballFilter(tokenizer, "English"));
        }
    }

    public virtual void TestFilterTokens()
    {
        SnowballFilter filter = new SnowballFilter(new TestTokenStream(), "English");
        CharTermAttribute termAtt = filter.GetAttribute(typeof(CharTermAttribute));
        OffsetAttribute offsetAtt = filter.GetAttribute(typeof(OffsetAttribute));
        TypeAttribute typeAtt = filter.GetAttribute(typeof(TypeAttribute));
        PayloadAttribute payloadAtt = filter.GetAttribute(typeof(PayloadAttribute));
        PositionIncrementAttribute posIncAtt = filter.GetAttribute(typeof(PositionIncrementAttribute));
        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = filter.GetAttribute(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        filter.IncrementToken();
        AssertEquals("accent", termAtt.ToString());
        AssertEquals(2, offsetAtt.StartOffset());
        AssertEquals(7, offsetAtt.EndOffset());
        AssertEquals("wrd", typeAtt.Type());
        AssertEquals(3, posIncAtt.GetPositionIncrement());
        AssertEquals(77, flagsAtt.GetFlags());
        AssertEquals(new BytesRef(new byte[] { 0, 1, 2, 3 }), payloadAtt.GetPayload());
    }

    private sealed class TestTokenStream : TokenStream
    {
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
        private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
        private readonly PayloadAttribute payloadAtt = AddAttribute(typeof(PayloadAttribute));
        private readonly PositionIncrementAttribute posIncAtt = AddAttribute(typeof(PositionIncrementAttribute));
        private readonly Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = AddAttribute(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        internal TestTokenStream() : base()
        {
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            termAtt.SetEmpty().Append("accents");
            offsetAtt.SetOffset(2, 7);
            typeAtt.SetType("wrd");
            posIncAtt.SetPositionIncrement(3);
            payloadAtt.SetPayload(new BytesRef(new byte[] { 0, 1, 2, 3 }));
            flagsAtt.SetFlags(77);
            return true;
        }
    }

    /// <summary>
    /// for testing purposes ONLY
    /// </summary>
    public static readonly IList<string> SNOWBALL_LANGS;
    static TestSnowball()
    {
        try
        {
            using (System.IO.Stream @in = typeof(TestSnowball).GetResourceAsStream("languages.txt"))
            {
                SNOWBALL_LANGS = WordlistLoader.GetLines(@in, StandardCharsets.UTF_8);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(e);
        }
    }

    public virtual void TestEmptyTerm()
    {
        foreach (string lang in SNOWBALL_LANGS)
        {
            Analyzer a = new AnonymousAnalyzer1();
            CheckOneTerm(a, "", "");
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new SnowballFilter(tokenizer, lang));
        }
    }

    public virtual void TestRandomStrings()
    {
        foreach (string lang in SNOWBALL_LANGS)
        {
            CheckRandomStrings(lang);
        }
    }

    public virtual void CheckRandomStrings(string snowballLanguage)
    {
        Analyzer a = new AnonymousAnalyzer2(snowballLanguage);
        CheckRandomData(Random(), a, 20 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer();
            return new TokenStreamComponents(t, new SnowballFilter(t, snowballLanguage));
        }

        private readonly string snowballLanguage;
        public AnonymousAnalyzer2(string snowballLanguage)
        {
            this.snowballLanguage = snowballLanguage;
        }
    }
}
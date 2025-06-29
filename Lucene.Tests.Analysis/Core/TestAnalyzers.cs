using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Analysis.Standard;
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

namespace Lucene.Analysis.Core;
public class TestAnalyzers : BaseTokenStreamTestCase
{
    public virtual void TestSimple()
    {
        Analyzer a = new SimpleAnalyzer();
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "foo      bar .  FOO <> BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "foo.bar.FOO.BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "U.S.A.", new string[] { "u", "s", "a" });
        AssertAnalyzesTo(a, "C++", new string[] { "c" });
        AssertAnalyzesTo(a, "B2B", new string[] { "b", "b" });
        AssertAnalyzesTo(a, "2B", new string[] { "b" });
        AssertAnalyzesTo(a, "\"QUOTED\" word", new string[] { "quoted", "word" });
        AssertEquals(new BytesRef("\"\\à3[]()! cz@"), a.Normalize("dummy", "\"\\À3[]()! Cz@"));
        a.Dispose();
    }

    public virtual void TestNull()
    {
        Analyzer a = new WhitespaceAnalyzer();
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "FOO", "BAR" });
        AssertAnalyzesTo(a, "foo      bar .  FOO <> BAR", new string[] { "foo", "bar", ".", "FOO", "<>", "BAR" });
        AssertAnalyzesTo(a, "foo.bar.FOO.BAR", new string[] { "foo.bar.FOO.BAR" });
        AssertAnalyzesTo(a, "U.S.A.", new string[] { "U.S.A." });
        AssertAnalyzesTo(a, "C++", new string[] { "C++" });
        AssertAnalyzesTo(a, "B2B", new string[] { "B2B" });
        AssertAnalyzesTo(a, "2B", new string[] { "2B" });
        AssertAnalyzesTo(a, "\"QUOTED\" word", new string[] { "\"QUOTED\"", "word" });
        AssertEquals(new BytesRef("\"\\À3[]()! Cz@"), a.Normalize("dummy", "\"\\À3[]()! Cz@"));
        a.Dispose();
    }

    public virtual void TestStop()
    {
        Analyzer a = new StopAnalyzer(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET);
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertAnalyzesTo(a, "foo a bar such FOO THESE BAR", new string[] { "foo", "bar", "foo", "bar" });
        AssertEquals(new BytesRef("\"\\à3[]()! cz@"), a.Normalize("dummy", "\"\\À3[]()! Cz@"));
        AssertEquals(new BytesRef("the"), a.Normalize("dummy", "the"));
        a.Dispose();
    }

    internal virtual void VerifyPayload(TokenStream ts)
    {
        PayloadAttribute payloadAtt = ts.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        ts.Reset();
        for (byte b = 1;; b++)
        {
            bool hasNext = ts.IncrementToken();
            if (!hasNext)
                break;
            // System.out.println("id="+System.identityHashCode(nextToken) + " " + t);
            // System.out.println("payload=" + (int)nextToken.getPayload().toByteArray()[0]);
            AssertEquals(b, payloadAtt.GetPayload().bytes[0]);
        }
    }

    // Make sure old style next() calls result in a new copy of payloads
    public virtual void TestPayloadCopy()
    {
        string s = "how now brown cow";
        TokenStream ts;
        ts = new WhitespaceTokenizer();
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(s));
        ts = new PayloadSetter(ts);
        VerifyPayload(ts);
        ts = new WhitespaceTokenizer();
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(s));
        ts = new PayloadSetter(ts);
        VerifyPayload(ts);
    }

    // LUCENE-1150: Just a compile time test, to ensure the
    // StandardAnalyzer constants remain publicly accessible
    public virtual void _testStandardConstants()
    {
        int x = StandardTokenizer.ALPHANUM;
        x = StandardTokenizer.NUM;
        x = StandardTokenizer.SOUTHEAST_ASIAN;
        x = StandardTokenizer.IDEOGRAPHIC;
        x = StandardTokenizer.HIRAGANA;
        x = StandardTokenizer.KATAKANA;
        x = StandardTokenizer.HANGUL;
        string[] y = StandardTokenizer.TOKEN_TYPES;
    }

    private class LowerCaseWhitespaceAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = Random().NextBoolean() ? new WhitespaceTokenizer() : new UnicodeWhitespaceTokenizer();
            return new TokenStreamComponents(tokenizer, new LowerCaseFilter(tokenizer));
        }
    }

    private class UpperCaseWhitespaceAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = Random().NextBoolean() ? new WhitespaceTokenizer() : new UnicodeWhitespaceTokenizer();
            return new TokenStreamComponents(tokenizer, new UpperCaseFilter(tokenizer));
        }
    }

    /// <summary>
    /// Test that LowercaseFilter handles entire unicode range correctly
    /// </summary>
    public virtual void TestLowerCaseFilter()
    {
        Analyzer a = new LowerCaseWhitespaceAnalyzer();
        // BMP
        AssertAnalyzesTo(a, "AbaCaDabA", new string[] { "abacadaba" });
        // supplementary
        AssertAnalyzesTo(a, "𐐖𐐖𐐖𐐖", new string[] { "𐐾𐐾𐐾𐐾" });
        AssertAnalyzesTo(a, "AbaCa𐐖DabA", new string[] { "abaca𐐾daba" });
        // unpaired lead surrogate
        AssertAnalyzesTo(a, "AbaC\ud801AdaBa", new string[] { "abac\ud801adaba" });
        // unpaired trail surrogate
        AssertAnalyzesTo(a, "AbaC\udc16AdaBa", new string[] { "abac\udc16adaba" });
        a.Dispose();
    }

    /// <summary>
    /// Test that LowercaseFilter handles entire unicode range correctly
    /// </summary>
    public virtual void TestUpperCaseFilter()
    {
        Analyzer a = new UpperCaseWhitespaceAnalyzer();
        // BMP
        AssertAnalyzesTo(a, "AbaCaDabA", new string[] { "ABACADABA" });
        // supplementary
        AssertAnalyzesTo(a, "𐐾𐐾𐐾𐐾", new string[] { "𐐖𐐖𐐖𐐖" });
        AssertAnalyzesTo(a, "AbaCa𐐾DabA", new string[] { "ABACA𐐖DABA" });
        // unpaired lead surrogate
        AssertAnalyzesTo(a, "AbaC\ud801AdaBa", new string[] { "ABAC\ud801ADABA" });
        // unpaired trail surrogate
        AssertAnalyzesTo(a, "AbaC\udc16AdaBa", new string[] { "ABAC\udc16ADABA" });
        a.Dispose();
    }

    /// <summary>
    /// Test that LowercaseFilter handles the lowercasing correctly if the term buffer has a trailing
    /// surrogate character leftover and the current term in the buffer ends with a corresponding
    /// leading surrogate.
    /// </summary>
    public virtual void TestLowerCaseFilterLowSurrogateLeftover()
    {
        // test if the limit of the termbuffer is correctly used with supplementary
        // chars
        WhitespaceTokenizer tokenizer = new WhitespaceTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("BogustermBogusterm\udc16"));
        LowerCaseFilter filter = new LowerCaseFilter(tokenizer);
        AssertTokenStreamContents(filter, new string[] { "bogustermbogusterm\udc16" });
        filter.Reset();
        string highSurEndingUpper = "BogustermBoguster\ud801";
        string highSurEndingLower = "bogustermboguster\ud801";
        tokenizer.SetReader(new System.IO.StringReader(highSurEndingUpper));
        AssertTokenStreamContents(filter, new string[] { highSurEndingLower });
        AssertTrue(filter.HasAttribute(typeof(CharTermAttribute)));
        char[] termBuffer = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute)).Buffer();
        int length = highSurEndingLower.Length;
        AssertEquals('\ud801', termBuffer[length - 1]);
    }

    public virtual void TestWhitespaceTokenizer()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer 𐐜test");
        WhitespaceTokenizer tokenizer = new WhitespaceTokenizer();
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "𐐜test" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer[] analyzers = new Analyzer[]
        {
            new WhitespaceAnalyzer(),
            new SimpleAnalyzer(),
            new StopAnalyzer(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET),
            new UnicodeWhitespaceAnalyzer()
        };
        foreach (Analyzer analyzer in analyzers)
        {
            CheckRandomData(Random(), analyzer, 100 * RANDOM_MULTIPLIER);
        }

        IOUtils.Dispose(analyzers);
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Analyzer[] analyzers = new Analyzer[]
        {
            new WhitespaceAnalyzer(),
            new SimpleAnalyzer(),
            new StopAnalyzer(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET),
            new UnicodeWhitespaceAnalyzer()
        };
        foreach (Analyzer analyzer in analyzers)
        {
            CheckRandomData(Random(), analyzer, 10 * RANDOM_MULTIPLIER, 8192);
        }

        IOUtils.Dispose(analyzers);
    }
}

internal sealed class PayloadSetter : TokenFilter
{
    internal PayloadAttribute payloadAtt;
    public PayloadSetter(TokenStream input) : base(input)
    {
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        p = new BytesRef(data, 0, 1);
    }

    internal byte[] data = new byte[1];
    internal BytesRef p;
    public override bool IncrementToken()
    {
        bool hasNext = input.IncrementToken();
        if (!hasNext)
            return false;
        // reuse the payload / byte[]
        payloadAtt.SetPayload(p);
        data[0]++;
        return true;
    }
}
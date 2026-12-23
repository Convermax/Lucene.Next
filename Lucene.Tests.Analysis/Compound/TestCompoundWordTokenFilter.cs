using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
using Lucene.Analysis.Compound.Hyphenation;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Util;
using Org.Xml.Sax;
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

namespace Lucene.Analysis.Compound;
public class TestCompoundWordTokenFilter : BaseTokenStreamTestCase
{
    private static CharArraySet MakeDictionary(params string[] dictionary)
    {
        return new CharArraySet(DummyArrays.AsList(dictionary), true);
    }

    public virtual void TestHyphenationCompoundWordsDA()
    {
        CharArraySet dict = MakeDictionary("læse", "hest");
        InputSource @is = new InputSource(GetType().GetResource("da_UTF8.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        HyphenationCompoundWordTokenFilter tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("min veninde som er lidt af en læsehest"), hyphenator, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false);
        AssertTokenStreamContents(tf, new string[] { "min", "veninde", "som", "er", "lidt", "af", "en", "læsehest", "læse", "hest" }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 0, 0 });
    }

    public virtual void TestHyphenationCompoundWordsDELongestMatch()
    {
        CharArraySet dict = MakeDictionary("basketball", "basket", "ball", "kurv");
        InputSource @is = new InputSource(GetType().GetResource("da_UTF8.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        // the word basket will not be added due to the longest match option
        HyphenationCompoundWordTokenFilter tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("basketballkurv"), hyphenator, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, 40, true);
        AssertTokenStreamContents(tf, new string[] { "basketballkurv", "basketball", "ball", "kurv" }, new int[] { 1, 0, 0, 0 });
    }

    /// <summary>
    /// With hyphenation-only, you can get a lot of nonsense tokens. This can be controlled with the
    /// min/max subword size.
    /// </summary>
    public virtual void TestHyphenationOnly()
    {
        InputSource @is = new InputSource(GetType().GetResource("da_UTF8.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        HyphenationCompoundWordTokenFilter tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("basketballkurv"), hyphenator, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, 2, 4);
        // min=2, max=4
        AssertTokenStreamContents(tf, new string[] { "basketballkurv", "ba", "sket", "ball", "bal", "kurv" });
        tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("basketballkurv"), hyphenator, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, 4, 6);
        // min=4, max=6
        AssertTokenStreamContents(tf, new string[] { "basketballkurv", "basket", "sket", "ball", "lkurv", "kurv" });
        tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("basketballkurv"), hyphenator, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, 4, 10);
        // min=4, max=10
        AssertTokenStreamContents(tf, new string[] { "basketballkurv", "basketball", "basketbal", "basket", "sketball", "sketbal", "sket", "ballkurv", "ball", "lkurv", "kurv" });
    }

    public virtual void TestDumbCompoundWordsSE()
    {
        CharArraySet dict = MakeDictionary("Bil", "Dörr", "Motor", "Tak", "Borr", "Slag", "Hammar", "Pelar", "Glas", "Ögon", "Fodral", "Bas", "Fiol", "Makare", "Gesäll", "Sko", "Vind", "Rute", "Torkare", "Blad");
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(WhitespaceMockTokenizer("Bildörr Bilmotor Biltak Slagborr Hammarborr Pelarborr Glasögonfodral Basfiolsfodral Basfiolsfodralmakaregesäll Skomakare Vindrutetorkare Vindrutetorkarblad abba"), dict);
        AssertTokenStreamContents(tf, new string[] { "Bildörr", "Bil", "dörr", "Bilmotor", "Bil", "motor", "Biltak", "Bil", "tak", "Slagborr", "Slag", "borr", "Hammarborr", "Hammar", "borr", "Pelarborr", "Pelar", "borr", "Glasögonfodral", "Glas", "ögon", "fodral", "Basfiolsfodral", "Bas", "fiol", "fodral", "Basfiolsfodralmakaregesäll", "Bas", "fiol", "fodral", "makare", "gesäll", "Skomakare", "Sko", "makare", "Vindrutetorkare", "Vind", "rute", "torkare", "Vindrutetorkarblad", "Vind", "rute", "blad", "abba" }, new int[] { 0, 0, 0, 8, 8, 8, 17, 17, 17, 24, 24, 24, 33, 33, 33, 44, 44, 44, 54, 54, 54, 54, 69, 69, 69, 69, 84, 84, 84, 84, 84, 84, 111, 111, 111, 121, 121, 121, 121, 137, 137, 137, 137, 156 }, new int[] { 7, 7, 7, 16, 16, 16, 23, 23, 23, 32, 32, 32, 43, 43, 43, 53, 53, 53, 68, 68, 68, 68, 83, 83, 83, 83, 110, 110, 110, 110, 110, 110, 120, 120, 120, 136, 136, 136, 136, 155, 155, 155, 155, 160 }, new int[] { 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 });
    }

    public virtual void TestDumbCompoundWordsSELongestMatch()
    {
        CharArraySet dict = MakeDictionary("Bil", "Dörr", "Motor", "Tak", "Borr", "Slag", "Hammar", "Pelar", "Glas", "Ögon", "Fodral", "Bas", "Fiols", "Makare", "Gesäll", "Sko", "Vind", "Rute", "Torkare", "Blad", "Fiolsfodral");
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(WhitespaceMockTokenizer("Basfiolsfodralmakaregesäll"), dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true);
        AssertTokenStreamContents(tf, new string[] { "Basfiolsfodralmakaregesäll", "Bas", "fiolsfodral", "makare", "gesäll" }, new int[] { 0, 0, 0, 0, 0, 0 }, new int[] { 26, 26, 26, 26, 26, 26 }, new int[] { 1, 0, 0, 0, 0, 0 });
    }

    public virtual void TestTypeOnExtractedWord()
    {
        CharArraySet dict = MakeDictionary("Schlüssel", "Kasten");
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(WhitespaceMockTokenizer("Schlüsselkasten"), dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true);
        string[] output = { "Schlüsselkasten", "Schlüssel", "kasten" };
        AssertTokenStreamContents(tf, output, new int[] { 0, 0, 0 }, new int[] { 15, 15, 15 }, new string[] { "word", "subword", "subword" }, new int[] { 1, 0, 0 }, null, null);
    }

    public virtual void TestTokenEndingWithWordComponentOfMinimumLength()
    {
        CharArraySet dict = MakeDictionary("ab", "cd", "ef");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("abcdef"));
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(tokenizer, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false);
        AssertTokenStreamContents(tf, new string[] { "abcdef", "ab", "cd", "ef" }, new int[] { 0, 0, 0, 0 }, new int[] { 6, 6, 6, 6 }, new int[] { 1, 0, 0, 0 });
    }

    public virtual void TestWordComponentWithLessThanMinimumLength()
    {
        CharArraySet dict = MakeDictionary("abc", "d", "efg");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("abcdefg"));
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(tokenizer, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false);
        // since "d" is shorter than the minimum subword size, it should not be added to the token
        // stream
        AssertTokenStreamContents(tf, new string[] { "abcdefg", "abc", "efg" }, new int[] { 0, 0, 0 }, new int[] { 7, 7, 7 }, new int[] { 1, 0, 0 });
    }

    public virtual void TestReset()
    {
        CharArraySet dict = MakeDictionary("Rind", "Fleisch", "Draht", "Schere", "Gesetz", "Aufgabe", "Überwachung");
        MockTokenizer wsTokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        // we will reset in a strange place
        wsTokenizer.SetEnableChecks(false);
        wsTokenizer.SetReader(new System.IO.StringReader("Rindfleischüberwachungsgesetz"));
        DictionaryCompoundWordTokenFilter tf = new DictionaryCompoundWordTokenFilter(wsTokenizer, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false);
        CharTermAttribute termAtt = tf.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        tf.Reset();
        AssertTrue(tf.IncrementToken());
        AssertEquals("Rindfleischüberwachungsgesetz", termAtt.ToString());
        AssertTrue(tf.IncrementToken());
        AssertEquals("Rind", termAtt.ToString());
        tf.End();
        tf.Dispose();
        wsTokenizer.SetReader(new System.IO.StringReader("Rindfleischüberwachungsgesetz"));
        tf.Reset();
        AssertTrue(tf.IncrementToken());
        AssertEquals("Rindfleischüberwachungsgesetz", termAtt.ToString());
    }

    public virtual void TestRetainMockAttribute()
    {
        CharArraySet dict = MakeDictionary("abc", "d", "efg");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader("abcdefg"));
        TokenStream stream = new MockRetainAttributeFilter(tokenizer);
        stream = new DictionaryCompoundWordTokenFilter(stream, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false);
        MockRetainAttribute retAtt = stream.AddAttribute<MockRetainAttribute>(typeof(MockRetainAttribute));
        stream.Reset();
        while (stream.IncrementToken())
        {
            AssertTrue("Custom attribute value was lost", retAtt.GetRetain());
        }
    }

    public virtual void TestLucene8124()
    {
        InputSource @is = new InputSource(GetType().GetResource("hyphenation-LUCENE-8124.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        HyphenationCompoundWordTokenFilter tf = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer("Rindfleisch"), hyphenator);
        AssertTokenStreamContents(tf, new string[] { "Rindfleisch", "Rind", "fleisch" });
    }

    public virtual void TestNoSubAndNoOverlap()
    {
        // LUCENE-8183
        string input = "fußballpumpe";
        InputSource @is = new InputSource(GetType().GetResource("hyphenation-LUCENE-8183.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        CharArraySet dictionary = MakeDictionary("fuß", "fußball", "ballpumpe", "ball", "pumpe");
        // test the default configuration
        HyphenationCompoundWordTokenFilter tf1 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary);
        AssertTokenStreamContents(tf1, new string[] { "fußballpumpe", "fußball", "fuß", "ballpumpe", "ball", "pumpe" });
        // test with onlyLongestMatch
        HyphenationCompoundWordTokenFilter tf2 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true);
        AssertTokenStreamContents(tf2, new string[] { "fußballpumpe", "fußball", "ballpumpe", "pumpe" });
        // test with noSub enabled and noOverlap disabled
        HyphenationCompoundWordTokenFilter tf3 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true, true, false);
        AssertTokenStreamContents(tf3, new string[] { "fußballpumpe", "fußball", "ballpumpe" });
        // assert that the onlyLongestMatch state does not matter if noSub is active
        HyphenationCompoundWordTokenFilter tf3b = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false, true, false);
        AssertTokenStreamContents(tf3b, new string[] { "fußballpumpe", "fußball", "ballpumpe" });
        // test with noOverlap enabled
        HyphenationCompoundWordTokenFilter tf4 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true, true, true);
        // NOTE: 'fußball' consumes 'ball' as possible start so 'ballpumpe' is not considered and
        // 'pumpe' is added
        AssertTokenStreamContents(tf4, new string[] { "fußballpumpe", "fußball", "pumpe" });
        // assert that the noSub and onlyLongestMatch states do not matter
        HyphenationCompoundWordTokenFilter tf4b = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false, false, true);
        AssertTokenStreamContents(tf4b, new string[] { "fußballpumpe", "fußball", "pumpe" });
        HyphenationCompoundWordTokenFilter tf4c = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true, false, true);
        AssertTokenStreamContents(tf4c, new string[] { "fußballpumpe", "fußball", "pumpe" });
    }

    public virtual void TestNoSubAndTokenInDictionary()
    {
        // LUCENE-8183
        // test that no subwords are added if the token is part of the dictionary and
        // onlyLongestMatch or noSub is present
        string input = "fußball";
        InputSource @is = new InputSource(GetType().GetResource("hyphenation-LUCENE-8183.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        CharArraySet dictionary = MakeDictionary("fußball", "fuß", "ball");
        // test the default configuration as baseline
        HyphenationCompoundWordTokenFilter tf5 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary);
        AssertTokenStreamContents(tf5, new string[] { "fußball", "fuß", "ball" });
        // when onlyLongestMatch is enabled fußball matches dictionary. So even so
        // fußball is not added as token it MUST prevent shorter matches to be added
        HyphenationCompoundWordTokenFilter tf6 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true, false, false);
        AssertTokenStreamContents(tf6, new string[] { "fußball" });
        // when noSub is enabled fuß and ball MUST NOT be added as subwords as fußball is in the
        // dictionary
        HyphenationCompoundWordTokenFilter tf7 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false, true, false);
        AssertTokenStreamContents(tf7, new string[] { "fußball" });
        // when noOverlap is enabled fuß and ball MUST NOT be added as subwords as fußball is in the
        // dictionary
        HyphenationCompoundWordTokenFilter tf8 = new HyphenationCompoundWordTokenFilter(WhitespaceMockTokenizer(input), hyphenator, dictionary, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, false, false, true);
        AssertTokenStreamContents(tf8, new string[] { "fußball" });
    }

    public interface MockRetainAttribute : Lucene.Util.Attribute
    {
        void SetRetain(bool attr);
        bool GetRetain();
    }

    public sealed class MockRetainAttributeImpl : AttributeImpl, MockRetainAttribute
    {
        private bool retain = false;
        public override void Clear()
        {
            retain = false;
        }

        public bool GetRetain()
        {
            return retain;
        }

        public void SetRetain(bool retain)
        {
            this.retain = retain;
        }

        public override void CopyTo(AttributeImpl target)
        {
            MockRetainAttribute t = (MockRetainAttribute)(target);
            t.SetRetain(retain);
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
            reflector(typeof(MockRetainAttribute), "retain", retain);
        }
    }

    private class MockRetainAttributeFilter : TokenFilter
    {
        internal MockRetainAttribute retainAtt;
        internal MockRetainAttributeFilter(TokenStream input) : base(input)
        {
            retainAtt = AddAttribute<MockRetainAttribute>(typeof(MockRetainAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                retainAtt.SetRetain(true);
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    // SOLR-2891
    // *CompoundWordTokenFilter blindly adds term length to offset, but this can take things out of
    // bounds
    // wrt original text if a previous filter increases the length of the word (in this case ü -> ue)
    // so in this case we behave like WDF, and preserve any modified offsets
    public virtual void TestInvalidOffsets()
    {
        CharArraySet dict = MakeDictionary("fall");
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("ü", "ue");
        NormalizeCharMap normMap = builder.Build();
        Analyzer analyzer = new AnonymousAnalyzer(dict, normMap);
        AssertAnalyzesTo(analyzer, "banküberfall", new string[] { "bankueberfall", "fall" }, new int[] { 0, 0 }, new int[] { 12, 12 });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenFilter filter = new DictionaryCompoundWordTokenFilter(tokenizer, dict);
            return new TokenStreamComponents(tokenizer, filter);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new MappingCharFilter(normMap, reader);
        }

        private readonly CharArraySet dict;
        private readonly NormalizeCharMap normMap;
        public AnonymousAnalyzer(CharArraySet dict, NormalizeCharMap normMap)
        {
            this.dict = dict;
            this.normMap = normMap;
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CharArraySet dict = MakeDictionary("a", "e", "i", "o", "u", "y", "bc", "def");
        Analyzer a = new AnonymousAnalyzer1(dict);
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
        InputSource @is = new InputSource(GetType().GetResource("da_UTF8.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        Analyzer b = new AnonymousAnalyzer2(hyphenator);
        CheckRandomData(Random(), b, 200 * RANDOM_MULTIPLIER);
        b.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new DictionaryCompoundWordTokenFilter(tokenizer, dict));
        }

        private readonly CharArraySet dict;
        public AnonymousAnalyzer1(CharArraySet dict)
        {
            this.dict = dict;
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenFilter filter = new HyphenationCompoundWordTokenFilter(tokenizer, hyphenator);
            return new TokenStreamComponents(tokenizer, filter);
        }

        private readonly HyphenationTree hyphenator;
        public AnonymousAnalyzer2(HyphenationTree hyphenator)
        {
            this.hyphenator = hyphenator;
        }
    }

    public virtual void TestEmptyTerm()
    {
        CharArraySet dict = MakeDictionary("a", "e", "i", "o", "u", "y", "bc", "def");
        Analyzer a = new AnonymousAnalyzer3(dict);
        CheckOneTerm(a, "", "");
        a.Dispose();
        InputSource @is = new InputSource(GetType().GetResource("da_UTF8.xml").ToExternalForm());
        HyphenationTree hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        Analyzer b = new AnonymousAnalyzer4(hyphenator);
        CheckOneTerm(b, "", "");
        b.Dispose();
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new DictionaryCompoundWordTokenFilter(tokenizer, dict));
        }

        private readonly CharArraySet dict;
        public AnonymousAnalyzer3(CharArraySet dict)
        {
            this.dict = dict;
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            TokenFilter filter = new HyphenationCompoundWordTokenFilter(tokenizer, hyphenator);
            return new TokenStreamComponents(tokenizer, filter);
        }

        private readonly HyphenationTree hyphenator;
        public AnonymousAnalyzer4(HyphenationTree hyphenator)
        {
            this.hyphenator = hyphenator;
        }
    }

    public virtual void TestDecompoundingWithConsumingChars()
    {
        CharArraySet dict = MakeDictionary("wein", "schwein", "fleisch");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        string searchTerm = "schweinefleisch";
        DictionaryCompoundWordTokenFilter tf = GetDictionaryCompoundWordTokenFilter(tokenizer, searchTerm, dict);
        AssertTokenStreamContents(tf, new string[] { searchTerm, "schwein", "fleisch" });
    }

    public virtual void TestDecompoundingWithConsumingChars2()
    {
        CharArraySet dict = MakeDictionary("waffe", "affe", "kampf");
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        string searchTerm = "nahkampfwaffen";
        DictionaryCompoundWordTokenFilter tf = GetDictionaryCompoundWordTokenFilter(tokenizer, searchTerm, dict);
        AssertTokenStreamContents(tf, new string[] { searchTerm, "kampf", "waffe" });
    }

    private DictionaryCompoundWordTokenFilter GetDictionaryCompoundWordTokenFilter(Tokenizer tokenizer, string searchTerm, CharArraySet dict)
    {
        tokenizer.SetReader(new System.IO.StringReader(searchTerm));
        return new DictionaryCompoundWordTokenFilter(tokenizer, dict, CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE, CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE, true);
    }
}
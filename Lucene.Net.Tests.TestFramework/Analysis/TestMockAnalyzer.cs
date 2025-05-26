using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public class TestMockAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test a configuration that behaves a lot like WhitespaceAnalyzer
    /// </summary>
    public virtual void TestWhitespace()
    {
        Analyzer a = new MockAnalyzer(Random());
        AssertAnalyzesTo(a, "A bc defg hiJklmn opqrstuv wxy z ", new string[] { "a", "bc", "defg", "hijklmn", "opqrstuv", "wxy", "z" });
        AssertAnalyzesTo(a, "aba cadaba shazam", new string[] { "aba", "cadaba", "shazam" });
        AssertAnalyzesTo(a, "break on whitespace", new string[] { "break", "on", "whitespace" });
    }

    /// <summary>
    /// Test a configuration that behaves a lot like SimpleAnalyzer
    /// </summary>
    public virtual void TestSimple()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        AssertAnalyzesTo(a, "a-bc123 defg+hijklmn567opqrstuv78wxy_z ", new string[] { "a", "bc", "defg", "hijklmn", "opqrstuv", "wxy", "z" });
        AssertAnalyzesTo(a, "aba4cadaba-Shazam", new string[] { "aba", "cadaba", "shazam" });
        AssertAnalyzesTo(a, "break+on/Letters", new string[] { "break", "on", "letters" });
    }

    /// <summary>
    /// Test a configuration that behaves a lot like KeywordAnalyzer
    /// </summary>
    public virtual void TestKeyword()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false);
        AssertAnalyzesTo(a, "a-bc123 defg+hijklmn567opqrstuv78wxy_z ", new string[] { "a-bc123 defg+hijklmn567opqrstuv78wxy_z " });
        AssertAnalyzesTo(a, "aba4cadaba-Shazam", new string[] { "aba4cadaba-Shazam" });
        AssertAnalyzesTo(a, "break+on/Nothing", new string[] { "break+on/Nothing" });
        // currently though emits no tokens for empty string: maybe we can do it,
        // but we don't want to emit tokens infinitely...
        AssertAnalyzesTo(a, "", new string[0]);
    }

    // Test some regular expressions as tokenization patterns
    /// <summary>
    /// Test a configuration where each character is a term
    /// </summary>
    public virtual void TestSingleChar()
    {
        CharacterRunAutomaton single = new CharacterRunAutomaton(new RegExp(".").ToAutomaton());
        Analyzer a = new MockAnalyzer(Random(), single, false);
        AssertAnalyzesTo(a, "foobar", new string[] { "f", "o", "o", "b", "a", "r" }, new int[] { 0, 1, 2, 3, 4, 5 }, new int[] { 1, 2, 3, 4, 5, 6 });
        CheckRandomData(Random(), a, 100);
    }

    /// <summary>
    /// Test a configuration where two characters makes a term
    /// </summary>
    public virtual void TestTwoChars()
    {
        CharacterRunAutomaton single = new CharacterRunAutomaton(new RegExp("..").ToAutomaton());
        Analyzer a = new MockAnalyzer(Random(), single, false);
        AssertAnalyzesTo(a, "foobar", new string[] { "fo", "ob", "ar" }, new int[] { 0, 2, 4 }, new int[] { 2, 4, 6 });
        // make sure when last term is a "partial" match that end() is correct
        AssertTokenStreamContents(a.TokenStream("bogus", "fooba"), new string[] { "fo", "ob" }, new int[] { 0, 2 }, new int[] { 2, 4 }, new int[] { 1, 1 }, 5);
        CheckRandomData(Random(), a, 100);
    }

    /// <summary>
    /// Test a configuration where three characters makes a term
    /// </summary>
    public virtual void TestThreeChars()
    {
        CharacterRunAutomaton single = new CharacterRunAutomaton(new RegExp("...").ToAutomaton());
        Analyzer a = new MockAnalyzer(Random(), single, false);
        AssertAnalyzesTo(a, "foobar", new string[] { "foo", "bar" }, new int[] { 0, 3 }, new int[] { 3, 6 });
        // make sure when last term is a "partial" match that end() is correct
        AssertTokenStreamContents(a.TokenStream("bogus", "fooba"), new string[] { "foo" }, new int[] { 0 }, new int[] { 3 }, new int[] { 1 }, 5);
        CheckRandomData(Random(), a, 100);
    }

    /// <summary>
    /// Test a configuration where word starts with one uppercase
    /// </summary>
    public virtual void TestUppercase()
    {
        CharacterRunAutomaton single = new CharacterRunAutomaton(new RegExp("[A-Z][a-z]*").ToAutomaton());
        Analyzer a = new MockAnalyzer(Random(), single, false);
        AssertAnalyzesTo(a, "FooBarBAZ", new string[] { "Foo", "Bar", "B", "A", "Z" }, new int[] { 0, 3, 6, 7, 8 }, new int[] { 3, 6, 7, 8, 9 });
        AssertAnalyzesTo(a, "aFooBar", new string[] { "Foo", "Bar" }, new int[] { 1, 4 }, new int[] { 4, 7 });
        CheckRandomData(Random(), a, 100);
    }

    /// <summary>
    /// Test a configuration that behaves a lot like StopAnalyzer
    /// </summary>
    public virtual void TestStop()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET);
        AssertAnalyzesTo(a, "the quick brown a fox", new string[] { "quick", "brown", "fox" }, new int[] { 2, 1, 2 });
    }

    /// <summary>
    /// Test a configuration that behaves a lot like KeepWordFilter
    /// </summary>
    public virtual void TestKeep()
    {
        CharacterRunAutomaton keepWords = new CharacterRunAutomaton(Operations.Complement(Operations.Union(Arrays.AsList(Automata.MakeString("foo"), Automata.MakeString("bar"))), DEFAULT_DETERMINIZE_WORK_LIMIT));
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, keepWords);
        AssertAnalyzesTo(a, "quick foo brown bar bar fox foo", new string[] { "foo", "bar", "bar", "foo" }, new int[] { 2, 2, 1, 2 });
    }

    /// <summary>
    /// Test a configuration that behaves a lot like LengthFilter
    /// </summary>
    public virtual void TestLength()
    {
        CharacterRunAutomaton length5 = new CharacterRunAutomaton(new RegExp(".{5,}").ToAutomaton());
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true, length5);
        AssertAnalyzesTo(a, "ok toolong fine notfine", new string[] { "ok", "fine" }, new int[] { 1, 2 });
    }

    /// <summary>
    /// Test MockTokenizer encountering a too long token
    /// </summary>
    public virtual void TestTooLongToken()
    {
        Analyzer whitespace = new AnonymousAnalyzer();
        AssertTokenStreamContents(whitespace.TokenStream("bogus", "test 123 toolong ok "), new string[] { "test", "123", "toolo", "ng", "ok" }, new int[] { 0, 5, 9, 14, 17 }, new int[] { 4, 8, 14, 16, 19 }, 20);
        AssertTokenStreamContents(whitespace.TokenStream("bogus", "test 123 toolo"), new string[] { "test", "123", "toolo" }, new int[] { 0, 5, 9 }, new int[] { 4, 8, 14 }, 14);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false, 5);
            return new TokenStreamComponents(t, t);
        }
    }

    public virtual void TestLUCENE_3042()
    {
        string testString = "t";
        Analyzer analyzer = new MockAnalyzer(Random());
        using (TokenStream stream = analyzer.TokenStream("dummy", testString))
        {
            stream.Reset();
            while (stream.IncrementToken())
            {
            }

            stream.End();
        }

        AssertAnalyzesTo(analyzer, testString, new string[] { "t" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), new MockAnalyzer(Random()), AtLeast(1000));
    }

    /// <summary>
    /// blast some random strings through differently configured tokenizers
    /// </summary>
    public virtual void TestRandomRegexps()
    {
        int iters = TEST_NIGHTLY ? AtLeast(30) : AtLeast(1);
        for (int i = 0; i < iters; i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(AutomatonTestUtil.RandomAutomaton(Random()), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            CharacterRunAutomaton dfa = new CharacterRunAutomaton(automaton);
            bool lowercase = Random().NextBoolean();
            int limit = TestUtil.NextInt(Random(), 0, 500);
            Analyzer a = new AnonymousAnalyzer1(dfa, lowercase, limit);
            CheckRandomData(Random(), a, 100);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(dfa, lowercase, limit);
            return new TokenStreamComponents(t, t);
        }

        private readonly CharacterRunAutomaton dfa;
        private readonly bool lowercase;
        private readonly int limit;
        public AnonymousAnalyzer1(CharacterRunAutomaton dfa, bool lowercase, int limit)
        {
            this.dfa = dfa;
            this.lowercase = lowercase;
            this.limit = limit;
        }
    }

    public virtual void TestForwardOffsets()
    {
        int num = AtLeast(1000);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomHtmlishString(Random(), 20);
            System.IO.StringReader reader = new System.IO.StringReader(s);
            MockCharFilter charfilter = new MockCharFilter(reader, 2);
            MockAnalyzer analyzer = new MockAnalyzer(Random());
            using (TokenStream ts = analyzer.TokenStream("bogus", charfilter))
            {
                ts.Reset();
                while (ts.IncrementToken())
                {
                }

                ts.End();
            }
        }
    }

    public virtual void TestWrapReader()
    {
        // LUCENE-5153: test that wrapping an analyzer's reader is allowed
        Random random = Random();
        Analyzer @delegate = new MockAnalyzer(random);
        Analyzer a = new AnonymousAnalyzerWrapper(@delegate.GetReuseStrategy(), @delegate);
        CheckOneTerm(a, "abc", "aabc");
    }

    private sealed class AnonymousAnalyzerWrapper : AnalyzerWrapper
    {
        protected override System.IO.TextReader WrapReader(string fieldName, System.IO.TextReader reader)
        {
            return new MockCharFilter(reader, 7);
        }

        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return @delegate;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy;
        private readonly Analyzer @delegate;
        public AnonymousAnalyzerWrapper(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy, Analyzer @delegate) : base(reuseStrategy)
        {
            this.@delegate = @delegate;
        }
    }

    public virtual void TestChangeGaps()
    {
        // LUCENE-5324: check that it is possible to change the wrapper's gaps
        int positionGap = Random().NextInt(1000);
        int offsetGap = Random().NextInt(1000);
        Analyzer @delegate = new MockAnalyzer(Random());
        Analyzer a = new AnonymousDelegatingAnalyzerWrapper(@delegate.GetReuseStrategy(), @delegate, positionGap, offsetGap);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), NewDirectory(), a);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType();
        ft.SetIndexOptions(IndexOptions.DOCS);
        ft.SetTokenized(true);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorPositions(true);
        ft.SetStoreTermVectorOffsets(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("f", "a", ft));
        doc.Add(new Org.Apache.Lucene.Document.Field("f", "a", ft));
        writer.AddDocument(doc);
        LeafReader reader = GetOnlyLeafReader(writer.GetReader());
        Fields fields = reader.TermVectors()[0];
        Terms terms = fields.Terms("f");
        Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
        AssertEquals(new BytesRef("a"), te.Next());
        PostingsEnum dpe = te.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, dpe.NextDoc());
        AssertEquals(2, dpe.Freq());
        AssertEquals(0, dpe.NextPosition());
        AssertEquals(0, dpe.StartOffset());
        int endOffset = dpe.EndOffset();
        AssertEquals(1 + positionGap, dpe.NextPosition());
        AssertEquals(1 + endOffset + offsetGap, dpe.EndOffset());
        AssertEquals(null, te.Next());
        reader.Dispose();
        writer.Dispose();
        writer.w.GetDirectory().Dispose();
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper : DelegatingAnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return @delegate;
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            return positionGap;
        }

        public override int GetOffsetGap(string fieldName)
        {
            return offsetGap;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy;
        private readonly Analyzer @delegate;
        private readonly // LUCENE-5324: check that it is possible to change the wrapper's gaps
        int positionGap;
        private readonly int offsetGap;
        public AnonymousDelegatingAnalyzerWrapper(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy, Analyzer @delegate, // LUCENE-5324: check that it is possible to change the wrapper's gaps
        int positionGap, int offsetGap) : base(fallbackStrategy)
        {
            this.@delegate = @delegate;
            this.positionGap = positionGap;
            this.offsetGap = offsetGap;
        }
    }
}
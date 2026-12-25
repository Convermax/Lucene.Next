using Lucene.Analysis.Core;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

public class TestPerFieldAnalyzerWrapper : BaseTokenStreamTestCase
{
    public virtual void TestPerField()
    {
        string text = "Qwerty";
        IDictionary<string, Analyzer> analyzerPerField = Collections.SingletonMap<string, Analyzer>("special", new SimpleAnalyzer());
        Analyzer defaultAnalyzer = new WhitespaceAnalyzer();
        PerFieldAnalyzerWrapper analyzer = new PerFieldAnalyzerWrapper(defaultAnalyzer, analyzerPerField.ToDictionary());
        using (TokenStream tokenStream = analyzer.GetTokenStream("field", text))
        {
            ICharTermAttribute termAtt = tokenStream.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            tokenStream.Reset();
            AssertTrue(tokenStream.IncrementToken());
            AssertEquals("WhitespaceAnalyzer does not lowercase", "Qwerty", termAtt.ToString());
            AssertFalse(tokenStream.IncrementToken());
            tokenStream.End();
        }

        using (TokenStream tokenStream = analyzer.GetTokenStream("special", text))
        {
            ICharTermAttribute termAtt = tokenStream.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            tokenStream.Reset();
            AssertTrue(tokenStream.IncrementToken());
            AssertEquals("SimpleAnalyzer lowercases", "qwerty", termAtt.ToString());
            AssertFalse(tokenStream.IncrementToken());
            tokenStream.End();
        }

        // TODO: fix this about PFAW, this is crazy
        analyzer.Dispose();
        defaultAnalyzer.Dispose();
        IOUtils.Dispose(analyzerPerField.Values());
    }

    public virtual void TestReuseWrapped()
    {
        string text = "Qwerty";
        Analyzer specialAnalyzer = new SimpleAnalyzer();
        Analyzer defaultAnalyzer = new WhitespaceAnalyzer();
        TokenStream ts1, ts2, ts3, ts4;
        PerFieldAnalyzerWrapper wrapper1 = new PerFieldAnalyzerWrapper(defaultAnalyzer, Collections.SingletonMap<string, Analyzer>("special", specialAnalyzer).ToDictionary());
        // test that the PerFieldWrapper returns the same instance as original Analyzer:
        ts1 = defaultAnalyzer.GetTokenStream("something", text);
        ts2 = wrapper1.GetTokenStream("something", text);
        ts3 = wrapper1.GetTokenStream("somethingElse", text);
        AssertSame(ts1, ts2);
        AssertSame(ts2, ts3);
        ts1 = specialAnalyzer.GetTokenStream("special", text);
        ts2 = wrapper1.GetTokenStream("special", text);
        AssertSame(ts1, ts2);
        // Wrap with another wrapper, which does *not* extend DelegatingAnalyzerWrapper:
        AnalyzerWrapper wrapper2 = new AnonymousAnalyzerWrapper(wrapper1.ReuseStrategy, wrapper1, specialAnalyzer, text);
        ts3 = wrapper2.GetTokenStream("special", text);
        AssertNotSame(ts1, ts3);
        AssertTrue(ts3 is ASCIIFoldingFilter);
        // check that cache did not get corrumpted:
        ts2 = wrapper1.GetTokenStream("special", text);
        AssertSame(ts1, ts2);
        // Wrap PerField with another PerField. In that case all TokenStreams returned must be the same:
        PerFieldAnalyzerWrapper wrapper3 = new PerFieldAnalyzerWrapper(wrapper1, Collections.SingletonMap<string, Analyzer>("moreSpecial", specialAnalyzer).ToDictionary());
        ts1 = specialAnalyzer.GetTokenStream("special", text);
        ts2 = wrapper3.GetTokenStream("special", text);
        AssertSame(ts1, ts2);
        ts3 = specialAnalyzer.GetTokenStream("moreSpecial", text);
        ts4 = wrapper3.GetTokenStream("moreSpecial", text);
        AssertSame(ts3, ts4);
        AssertSame(ts2, ts3);
        IOUtils.Dispose(wrapper3, wrapper2, wrapper1, specialAnalyzer, defaultAnalyzer);
    }

    private sealed class AnonymousAnalyzerWrapper : AnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return wrapper1;
        }

        protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
        {
            AssertNotSame(specialAnalyzer.GetTokenStream("special", text), components.GetTokenStream());
            TokenFilter filter = new ASCIIFoldingFilter(components.GetTokenStream());
            return new TokenStreamComponents(components.Source, filter);
        }

        private readonly PerFieldAnalyzerWrapper wrapper1;
        private readonly Analyzer specialAnalyzer;
        private readonly string text;
        public AnonymousAnalyzerWrapper(ReuseStrategy reuseStrategy, PerFieldAnalyzerWrapper wrapper1, Analyzer specialAnalyzer, string text) : base(reuseStrategy)
        {
            this.wrapper1 = wrapper1;
            this.specialAnalyzer = specialAnalyzer;
            this.text = text;
        }
    }

    public virtual void TestCharFilters()
    {
        Analyzer a = new AnonymousAnalyzer();
        AssertAnalyzesTo(a, "ab", new string[] { "aab" }, new int[] { 0 }, new int[] { 2 });
        // now wrap in PFAW
        PerFieldAnalyzerWrapper p = new PerFieldAnalyzerWrapper(a, Collections.EmptyMap<string, Analyzer>().ToDictionary());
        AssertAnalyzesTo(p, "ab", new string[] { "aab" }, new int[] { 0 }, new int[] { 2 });
        p.Dispose();
        // TODO: fix this about PFAW, its a trap
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }

        protected override TextReader InitReader(string fieldName, TextReader reader)
        {
            return new MockCharFilter(reader, 7);
        }
    }
}

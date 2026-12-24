using J2N;
using J2N.Threading.Atomic;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis;

public class TestAnalyzerWrapper : LuceneTestCase
{
    public virtual void TestSourceDelegation()
    {
        AtomicBoolean sourceCalled = new AtomicBoolean(false);
        Analyzer analyzer = new AnonymousAnalyzer(sourceCalled);
        Analyzer wrapped = new AnonymousAnalyzerWrapper(analyzer.GetReuseStrategy(), analyzer);
        using (TokenStream ts = wrapped.TokenStream("", "text"))
        {
            if (Asserts.Enabled && !(ts != null))
                throw new InvalidOperationException("ts!=null");
            AssertTrue(sourceCalled.Get());
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(((_) =>
            {
                sourceCalled.Set(true);
            }), new CannedTokenStream());
        }

        private readonly AtomicBoolean sourceCalled;
        public AnonymousAnalyzer(AtomicBoolean sourceCalled)
        {
            this.sourceCalled = sourceCalled;
        }
    }

    private sealed class AnonymousAnalyzerWrapper : AnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return analyzer;
        }

        protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
        {
            return new TokenStreamComponents(components.GetSource(), new LowerCaseFilter(components.GetTokenStream()));
        }

        private readonly Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy;
        private readonly Analyzer analyzer;
        public AnonymousAnalyzerWrapper(Lucene.Analysis.Analyzer.ReuseStrategy reuseStrategy, Analyzer analyzer) : base(reuseStrategy)
        {
            this.analyzer = analyzer;
        }
    }
}

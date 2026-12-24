using Lucene.Analysis.Standard;
using Lucene.Tests.Util;

namespace Lucene.Analysis;

public class TestAbstractAnalysisFactory : LuceneTestCase
{
    public virtual void TestLookupTokenizerSPIName()
    {
        AssertEquals("standard", AnalysisSPILoader<StandardTokenizerFactory>.LookupSPIName(typeof(StandardTokenizerFactory)));
        AssertEquals("standard", TokenizerFactory.FindSPIName(typeof(StandardTokenizerFactory)));
    }

    public virtual void TestLookupCharFilterSPIName()
    {
        AssertEquals("fake", AnalysisSPILoader<FakeCharFilterFactory>.LookupSPIName(typeof(FakeCharFilterFactory)));
        AssertEquals("fake", CharFilterFactory.FindSPIName(typeof(FakeCharFilterFactory)));
    }

    public virtual void TestLookupTokenFilterSPIName()
    {
        AssertEquals("fake", AnalysisSPILoader<FakeTokenFilterFactory>.LookupSPIName(typeof(FakeTokenFilterFactory)));
        AssertEquals("fake", TokenFilterFactory.FindSPIName(typeof(FakeTokenFilterFactory)));
    }
}

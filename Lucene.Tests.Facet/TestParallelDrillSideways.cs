using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.Facet;

public class TestParallelDrillSideways : TestDrillSideways
{
    private static TaskScheduler executor;

    [BeforeClass]
    public static void PrepareExecutor()
    {
        executor = TestTaskSchedulers.CreateLimited(Math.Max(2, Environment.ProcessorCount));
    }

    [AfterClass]
    public static void ShutdownExecutor()
    {
        executor = null;
    }

    protected override DrillSideways GetNewDrillSideways(IndexSearcher searcher, FacetsConfig config, SortedSetDocValuesReaderState state)
    {
        return new DrillSideways(searcher, config, null, state, executor);
    }

    protected override DrillSideways GetNewDrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new DrillSideways(searcher, config, taxoReader, null, executor);
    }

    protected override DrillSideways GetNewDrillSidewaysScoreSubdocsAtOnce(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new AnonymousDrillSideways(searcher, config, taxoReader);
    }

    private sealed class AnonymousDrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader) : DrillSideways(searcher, config, taxoReader, null, executor)
    {
        protected override bool ScoreSubDocsAtOnce()
        {
            return true;
        }
    }

    protected override DrillSideways GetNewDrillSidewaysBuildFacetsResult(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new AnonymousDrillSideways1(this, taxoReader, config, searcher);
    }

    private sealed class AnonymousDrillSideways1(TestParallelDrillSideways pclass, TaxonomyReader taxoReader, FacetsConfig config, IndexSearcher searcher) : DrillSideways(searcher, config, taxoReader, null, executor)
    {
        protected override Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
        {
            Dictionary<string, Facets> drillSidewaysFacets = new Dictionary<string, Facets>();
            Facets drillDownFacets = pclass.GetTaxonomyFacetCounts(taxoReader, config, drillDowns);
            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    drillSidewaysFacets.Put(drillSidewaysDims[i], pclass.GetTaxonomyFacetCounts(taxoReader, config, drillSideways[i]));
                }
            }

            if (drillSidewaysFacets.IsEmpty())
            {
                return drillDownFacets;
            }
            else
            {
                return new MultiFacets(drillSidewaysFacets, drillDownFacets);
            }
        }
    }
}

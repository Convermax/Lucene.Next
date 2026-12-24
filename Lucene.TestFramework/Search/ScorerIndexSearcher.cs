using J2N;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class ScorerIndexSearcher : IndexSearcher
{
    /// <summary>
    /// Creates a searcher searching the provided index. Search on individual segments will be run in
    /// the provided {@link Executor}.
    /// </summary>
    /// <remarks>@seeIndexSearcher#IndexSearcher(IndexReader, Executor)</remarks>
    public ScorerIndexSearcher(IndexReader r, Executor executor) : base(r, executor)
    {
    }

    /// <summary>
    /// Creates a searcher searching the provided index.
    /// </summary>
    /// <remarks>@seeIndexSearcher#IndexSearcher(IndexReader)</remarks>
    public ScorerIndexSearcher(IndexReader r) : base(r)
    {
    }

    protected override void SearchLeaf(LeafReaderContext ctx, int minDocId, int maxDocId, Weight weight, Collector collector)
    {
        Weight filterWeight = new AnonymousFilterWeight(weight);
        base.SearchLeaf(ctx, minDocId, maxDocId, filterWeight, collector);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return @in[leadCost];
        }

        public override BulkScorer BulkScorer()
        {
            // Don't delegate to `in` to make sure we get a DefaultBulkScorer
            return base.BulkScorer();
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        private readonly ScorerSupplier @in;
        public AnonymousScorerSupplier(ScorerSupplier @in)
        {
            this.@in = @in;
        }
    }

    private sealed class AnonymousFilterWeight : FilterWeight
    {
        public AnonymousFilterWeight(Weight @in) : base(@in)
        {
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier @in = base.ScorerSupplier(context);
            if (@in == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(@in);
        }
    }
}

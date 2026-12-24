using J2N;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class AssertingIndexSearcher : IndexSearcher
{
    internal readonly Random random;
    public AssertingIndexSearcher(Random random, IndexReader r) : base(r)
    {
        this.random = new Random(random.NextInt());
    }

    public AssertingIndexSearcher(Random random, IndexReaderContext context) : base(context)
    {
        this.random = new Random(random.NextInt());
    }

    public AssertingIndexSearcher(Random random, IndexReader r, ExecutorService ex) : base(r, ex)
    {
        this.random = new Random(random.NextInt());
    }

    public AssertingIndexSearcher(Random random, IndexReaderContext context, ExecutorService ex) : base(context, ex)
    {
        this.random = new Random(random.NextInt());
    }

    public override Weight CreateWeight(Query query, ScoreMode scoreMode, float boost)
    {
        // this adds assertions to the inner weights/scorers too
        return new AssertingWeight(random, base.CreateWeight(query, scoreMode, boost), scoreMode);
    }

    public override Query Rewrite(Query original)
    {
        // TODO: use the more sophisticated QueryUtils.check sometimes!
        QueryUtils.Check(original);
        Query rewritten = base.Rewrite(original);
        QueryUtils.Check(rewritten);
        return rewritten;
    }

    protected override void Search(LeafReaderContextPartition[] leaves, Weight weight, Collector collector)
    {
        if (Asserts.Enabled && !(weight is AssertingWeight))
            throw new InvalidOperationException("weightisAssertingWeight");
        AssertingCollector assertingCollector = AssertingCollector.Wrap(collector);
        base.Search(leaves, weight, assertingCollector);
        if (Asserts.Enabled && !(assertingCollector.hasFinishedCollectingPreviousLeaf))
            throw new InvalidOperationException("assertingCollector.hasFinishedCollectingPreviousLeaf");
    }

    public override string ToString()
    {
        return "AssertingIndexSearcher(" + base.ToString() + ")";
    }
}

using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Tests.Search;

public class FixedBitSetCollector : SimpleCollector
{
    private readonly FixedBitSet bitSet;
    private int docBase;
    internal FixedBitSetCollector(int maxDoc)
    {
        this.bitSet = new FixedBitSet(maxDoc);
    }

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        docBase = context.docBase;
    }

    public override void Collect(int doc)
    {
        bitSet.Set(docBase + doc);
    }

    public override ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    /// <summary>
    /// Creates a {@link CollectorManager} that can concurrently collect matching docs in a {@link
    /// FixedBitSet}
    /// </summary>
    public static ICollectorManager<FixedBitSetCollector, FixedBitSet> CreateManager(int maxDoc)
    {
        return new AnonymousCollectorManager(maxDoc);
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<FixedBitSetCollector, FixedBitSet>
    {
        public FixedBitSetCollector NewCollector()
        {
            return new FixedBitSetCollector(maxDoc);
        }

        public FixedBitSet Reduce(ICollection<FixedBitSetCollector> collectors)
        {
            FixedBitSet reduced = new FixedBitSet(maxDoc);
            foreach (FixedBitSetCollector collector in collectors)
            {
                reduced.Or(collector.bitSet);
            }

            return reduced;
        }

        private readonly int maxDoc;
        public AnonymousCollectorManager(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }
}

using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A <see cref="IBitSetProducer"/> that wraps a query and caches matching <see cref="BitSet"/>s per segment.
/// </summary>
public class QueryBitSetProducer : IBitSetProducer
{
    private readonly Query query;
    internal readonly IDictionary<IndexReader.CacheKey, BitSet> cache = Collections.SynchronizedMap(new WeakHashMap<IndexReader.CacheKey, BitSet>());

    /// <summary>
    /// Wraps another query's result and caches it into bitsets.
    /// </summary>
    /// <param name="query">Query to cache results of</param>
    public QueryBitSetProducer(Query query)
    {
        this.query = query;
    }

    /// <summary>
    /// Gets the contained query.
    /// </summary>
    /// <returns>the contained query.</returns>
    public virtual Query Query => query;

    private static readonly BitSet Sentinel = new FixedBitSet(0);

    public virtual BitSet GetBitSet(LeafReaderContext context)
    {
        LeafReader reader = context.Reader;
        IndexReader.ICacheHelper cacheHelper = reader.CoreCacheHelper;

        BitSet bitSet = null;
        if (cacheHelper != null)
        {
            bitSet = cache.GetValueOrDefaultNullable(cacheHelper.Key, null);
        }

        if (bitSet == null)
        {
            IndexReaderContext topLevelContext = ReaderUtil.GetTopLevelContext(context);
            IndexSearcher searcher = new IndexSearcher(topLevelContext);
            searcher.QueryCache = null;
            Query rewritten = searcher.Rewrite(query);
            Weight weight = searcher.CreateWeight(rewritten, Lucene.Search.ScoreMode.CompleteNoScores, 1);
            Scorer s = weight.GetScorer(context);

            if (s == null)
            {
                bitSet = Sentinel;
            }
            else
            {
                bitSet = BitSet.Of(s.GetIterator(), context.Reader.MaxDoc);
            }

            if (cacheHelper != null)
            {
                cache.Put(cacheHelper.Key, bitSet);
            }
        }

        return bitSet == Sentinel ? null : bitSet;
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + query.ToString() + ")";
    }

    public override bool Equals(object o)
    {
        if (o == null || GetType() != o.GetType())
        {
            return false;
        }

        QueryBitSetProducer other = (QueryBitSetProducer)o;
        return this.query.Equals(other.query);
    }

    public override int GetHashCode()
    {
        return 31 * GetType().GetHashCode() + query.GetHashCode();
    }
}

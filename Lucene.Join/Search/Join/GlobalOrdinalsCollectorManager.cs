using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

using LongValues = Lucene.Util.LongValues;

/// <summary>
/// A <see cref="ICollectorManager{TCollector, TResult}"/> that collects all ordinals from a specified field matching the query.
/// All per-slice collectors share a single <c>long[]</c> sized to the global value count,
/// so memory is O(globalValueCount) regardless of the number of slices or segment cardinality.
/// Global ordinal remapping happens during collection, and <see cref="Reduce"/> assembles the final
/// <see cref="LongBitSet"/> from the shared array.
/// </summary>
internal sealed class GlobalOrdinalsCollectorManager : ICollectorManager<ICollector, LongBitSet>
{
    private readonly string field;
    private readonly OrdinalMap ordinalMap;
    private readonly long valueCount;
    // Single shared bitset written atomically by all collector slices.
    private readonly long[] sharedBits;

    internal GlobalOrdinalsCollectorManager(string field, OrdinalMap ordinalMap, long valueCount)
    {
        this.field = field;
        this.ordinalMap = ordinalMap;
        this.valueCount = valueCount;
        this.sharedBits = new long[LongBitSet.Bits2words(valueCount)];
    }

    public ICollector NewCollector()
    {
        return new AnonymousCollector(this);
    }

    private sealed class AnonymousCollector(GlobalOrdinalsCollectorManager pclass) : ICollector
    {
        public ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            SortedDocValues docTermOrds = DocValues.GetSorted(context.Reader, pclass.field);
            LongValues globalOrds = pclass.ordinalMap == null ? null : pclass.ordinalMap.GetGlobalOrds(context.Ord);
            return new AnonymousLeafCollector(pclass, docTermOrds, globalOrds);
        }

        private sealed class AnonymousLeafCollector(GlobalOrdinalsCollectorManager pclass, SortedDocValues docTermOrds, LongValues globalOrds) : ILeafCollector
        {
            public void SetScorer(Scorable scorer)
            {
            }

            public void Collect(int doc)
            {
                if (docTermOrds.AdvanceExact(doc))
                {
                    long segOrd = docTermOrds.OrdValue;
                    pclass.SetGlobalOrdBit(globalOrds == null ? segOrd : globalOrds.Get(segOrd));
                }
            }
        }

        public Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
    }

    public LongBitSet Reduce(ICollection<ICollector> collectors)
    {
        int numWords = sharedBits.Length;
        long[] words = new long[numWords];
        for (int i = 0; i < numWords; i++)
        {
            words[i] = Interlocked.Read(ref sharedBits[i]);
        }

        return new LongBitSet(words, valueCount);
    }

    private void SetGlobalOrdBit(long globalOrd)
    {
        int wordIndex = (int)(globalOrd >> 6);
        long bit = 1L << (int)globalOrd;
        Interlocked.Or(ref sharedBits[wordIndex], bit);
    }
}

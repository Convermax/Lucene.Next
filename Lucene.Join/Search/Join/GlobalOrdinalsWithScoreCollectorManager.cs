using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

using LongValues = Lucene.Util.LongValues;

internal class GlobalOrdinalsWithScoreCollectorManager : ICollectorManager<ICollector, JavaVoid>
{
    // pick a number that reduces contention without creating too many locks
    internal readonly string field;
    internal readonly ScoreMode scoreMode;
    internal readonly bool doMinMax;
    internal readonly int min;
    internal readonly int max;
    internal readonly long valueCount;
    internal readonly OrdinalMap ordinalMap;
    internal readonly LongBitSet collectedOrds;
    // note: we only lock when collecting since the operation here is: do all the collection, and then
    // become immutable when we can have any number of concurrent readers. Locks are per-block and
    // guard the match bits, scores and occurrence counts of that block together. Several slices can
    // collect concurrently, including different partitions of the same segment, so this is needed
    // with or without an ordinal map.
    internal readonly Lock[] locks;

    // also written concurrently
    protected readonly Scores scores;
    protected readonly Occurrences occurrences;

    internal GlobalOrdinalsWithScoreCollectorManager(string field, OrdinalMap ordinalMap, long valueCount, ScoreMode scoreMode, int min, int max)
    {
        if (valueCount > int.MaxValue)
        {
            // We simply don't support more than
            throw new InvalidOperationException("Can't collect more than [" + int.MaxValue + "] ids");
        }

        this.field = field;
        this.scoreMode = scoreMode;
        this.doMinMax = min > 1 || max < int.MaxValue;
        this.min = min;
        this.max = max;
        this.valueCount = valueCount;
        this.ordinalMap = ordinalMap;
        this.collectedOrds = new LongBitSet(valueCount);
        if (scoreMode != ScoreMode.None)
        {
            this.scores = new Scores(valueCount, Unset());
        }
        else
        {
            this.scores = new Scores(0, Unset());
        }

        if (scoreMode == ScoreMode.Avg || doMinMax)
        {
            this.occurrences = new Occurrences(valueCount);
        }
        else
        {
            this.occurrences = null;
        }

        this.locks = new Lock[NumBlocks(valueCount)];
        for (int i = 0; i < locks.Length; i++)
        {
            locks[i] = new Lock();
        }
    }

    public virtual ICollector NewCollector()
    {
        return scoreMode switch
        {
            ScoreMode.Total => new Sum(this),
            ScoreMode.Min => new Min(this),
            ScoreMode.Max => new Max(this),
            ScoreMode.Avg => new Avg(this),
            ScoreMode.None => new NoScore(this),
            _ => throw new ArgumentException("unsupported score mode " + scoreMode)
        };
    }

    public virtual JavaVoid Reduce(ICollection<ICollector> collectors)
    {
        // results are provided via side-effect
        return null;
    }

    private LongValues GlobalOrds(LeafReaderContext context)
    {
        // With a single segment there is no ordinal map: segment ordinals are the global ordinals.
        return ordinalMap == null ? LongValues.Identity : ordinalMap.GetGlobalOrds(context.Ord);
    }

    public virtual bool Match(int globalOrd)
    {
        if (collectedOrds.Get(globalOrd))
        {
            if (doMinMax)
            {
                int occurrence = occurrences.GetOccurrence(globalOrd);
                return occurrence >= min && occurrence <= max;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    public virtual float Score(int globalOrdinal)
    {
        return scoreMode switch
        {
            ScoreMode.None => 1F,
            ScoreMode.Avg => (float)(scores.GetScore(globalOrdinal) / occurrences.GetOccurrence(globalOrdinal)),
            ScoreMode.Min or ScoreMode.Max or ScoreMode.Total => (float)scores.GetScore(globalOrdinal),
            _ => throw new ArgumentException("unsupported score mode " + scoreMode)
        };
    }

    internal abstract class GlobalOrdinalsWithScoreCollector(GlobalOrdinalsWithScoreCollectorManager pclass) : ICollector
    {
        protected readonly GlobalOrdinalsWithScoreCollectorManager pclass = pclass;

        protected internal abstract void DoScore(int globalOrd, double existingScore, double newScore);

        public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            SortedDocValues docTermOrds = DocValues.GetSorted(context.Reader, pclass.field);
            return new OrdinalCollector(pclass, this, docTermOrds, pclass.GlobalOrds(context));
        }

        public virtual Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.Complete;

        internal sealed class OrdinalCollector : ILeafCollector
        {
            private readonly GlobalOrdinalsWithScoreCollectorManager pclass;
            private readonly GlobalOrdinalsWithScoreCollector collector;
            private readonly SortedDocValues docTermOrds;
            private readonly LongValues segmentOrdToGlobalOrdLookup;
            private Scorable scorer;

            internal OrdinalCollector(GlobalOrdinalsWithScoreCollectorManager pclass, GlobalOrdinalsWithScoreCollector collector, SortedDocValues docTermOrds, LongValues segmentOrdToGlobalOrdLookup)
            {
                this.pclass = pclass;
                this.collector = collector;
                this.docTermOrds = docTermOrds;
                this.segmentOrdToGlobalOrdLookup = segmentOrdToGlobalOrdLookup;
            }

            public void Collect(int doc)
            {
                if (docTermOrds.AdvanceExact(doc))
                {
                    int globalOrd = (int)segmentOrdToGlobalOrdLookup.Get(docTermOrds.OrdValue);
                    // The scorer is owned by this leaf collector, so score outside the lock.
                    double newScore = scorer.Score();
                    lock (pclass.locks[globalOrd / arraySize])
                    {
                        CollectOrd(globalOrd, newScore);
                    }
                }
            }

            private void CollectOrd(int globalOrd, double newScore)
            {
                pclass.collectedOrds.Set(globalOrd);
                double existingScore = pclass.scores.GetScore(globalOrd);
                collector.DoScore(globalOrd, existingScore, newScore);
                if (pclass.occurrences != null)
                {
                    pclass.occurrences.Increment(globalOrd);
                }
            }

            public void SetScorer(Scorable scorer)
            {
                this.scorer = scorer;
            }
        }
    }

    internal sealed class Min(GlobalOrdinalsWithScoreCollectorManager pclass) : GlobalOrdinalsWithScoreCollector(pclass)
    {
        protected internal override void DoScore(int globalOrd, double existingScore, double newScore)
        {
            pclass.scores.SetScore(globalOrd, Math.Min(existingScore, newScore));
        }
    }

    internal sealed class Max(GlobalOrdinalsWithScoreCollectorManager pclass) : GlobalOrdinalsWithScoreCollector(pclass)
    {
        protected internal override void DoScore(int globalOrd, double existingScore, double newScore)
        {
            pclass.scores.SetScore(globalOrd, Math.Max(existingScore, newScore));
        }
    }

    internal sealed class Sum(GlobalOrdinalsWithScoreCollectorManager pclass) : GlobalOrdinalsWithScoreCollector(pclass)
    {
        protected internal override void DoScore(int globalOrd, double existingScore, double newScore)
        {
            pclass.scores.SetScore(globalOrd, existingScore + newScore);
        }
    }

    internal sealed class Avg(GlobalOrdinalsWithScoreCollectorManager pclass) : GlobalOrdinalsWithScoreCollector(pclass)
    {
        protected internal override void DoScore(int globalOrd, double existingScore, double newScore)
        {
            pclass.scores.SetScore(globalOrd, existingScore + newScore);
        }
    }

    internal sealed class NoScore(GlobalOrdinalsWithScoreCollectorManager pclass) : GlobalOrdinalsWithScoreCollector(pclass)
    {
        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            SortedDocValues docTermOrds = DocValues.GetSorted(context.Reader, pclass.field);
            LongValues segmentOrdToGlobalOrdLookup = pclass.GlobalOrds(context);
            return new AnonymousLeafCollector(pclass, docTermOrds, segmentOrdToGlobalOrdLookup);
        }

        private sealed class AnonymousLeafCollector(GlobalOrdinalsWithScoreCollectorManager pclass, SortedDocValues docTermOrds, LongValues segmentOrdToGlobalOrdLookup) : ILeafCollector
        {
            public void SetScorer(Scorable scorer)
            {
            }

            public void Collect(int doc)
            {
                if (docTermOrds.AdvanceExact(doc))
                {
                    int globalOrd = (int)segmentOrdToGlobalOrdLookup.Get(docTermOrds.OrdValue);
                    lock (pclass.locks[globalOrd / arraySize])
                    {
                        CollectOrd(globalOrd);
                    }
                }
            }

            private void CollectOrd(int globalOrd)
            {
                pclass.collectedOrds.Set(globalOrd);
                pclass.occurrences.Increment(globalOrd);
            }
        }

        protected internal override void DoScore(int globalOrd, double existingScore, double newScore)
        {
        }

        public override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
    }

    internal virtual double Unset()
    {
        return scoreMode switch
        {
            ScoreMode.Avg or ScoreMode.Total or ScoreMode.None => 0,
            ScoreMode.Min => double.PositiveInfinity,
            ScoreMode.Max => double.NegativeInfinity,
            _ => throw new ArgumentException("unsupported score mode " + scoreMode)
        };
    }

    // Because the global ordinal is directly used as a key to a score we should be somewhat smart
    // about allocating the scores array. Most of the times not all docs match so splitting the scores
    // array up in blocks can prevent creation of huge arrays.  Also working with smaller arrays is
    // supposed to be more gc friendly.
    //
    // At first a hash map implementation would make sense, but in the case that more than half of
    // docs match this becomes more expensive then just using an array.

    // Note: because the lock-striping is done over a BitSet build over longs, this number must be a
    // multiple of 64. Otherwise a long could be split between two locks and two threads could acquire
    // a lock on the same long in the BitSet.  If this were ever made into a parameter we'd want to
    // elevate that to a runtime exception (ecjLint won't allow us to assert or test this assertion
    // since it's constant).
    //
    // assert arraySize % Long.SIZE != 0: "arraySize (number of locks) must be a multiple of 64";
    internal static readonly int arraySize = 4096;

    internal sealed class Scores
    {
        // Accumulated in double precision because float addition isn't associative, so summing the
        // same per-document scores in a different order may round to a different float.
        internal readonly double[][] blocks;
        internal readonly double unset;

        internal Scores(long valueCount, double unset)
        {
            blocks = new double[NumBlocks(valueCount)][];
            this.unset = unset;
        }

        public void SetScore(int globalOrdinal, double score)
        {
            int block = globalOrdinal / arraySize;
            int offset = globalOrdinal % arraySize;
            double[] scores = blocks[block];
            if (scores == null)
            {
                blocks[block] = scores = new double[arraySize];
                if (unset != 0D)
                {
                    Arrays.Fill(scores, unset);
                }
            }

            scores[offset] = score;
        }

        public double GetScore(int globalOrdinal)
        {
            int block = globalOrdinal / arraySize;
            int offset = globalOrdinal % arraySize;
            if (blocks.Length > 0 && blocks[block] != null)
            {
                return blocks[block][offset];
            }
            else
            {
                return unset;
            }
        }
    }

    internal sealed class Occurrences
    {
        internal readonly int[][] blocks;

        internal Occurrences(long valueCount)
        {
            blocks = new int[NumBlocks(valueCount)][];
        }

        public void Increment(int globalOrdinal)
        {
            int block = globalOrdinal / arraySize;
            int offset = globalOrdinal % arraySize;
            int[] occurrences = blocks[block];
            if (occurrences == null)
            {
                blocks[block] = occurrences = new int[arraySize];
            }

            occurrences[offset]++;
        }

        public int GetOccurrence(int globalOrdinal)
        {
            int block = globalOrdinal / arraySize;
            int offset = globalOrdinal % arraySize;
            int[] occurrences = blocks[block];
            return occurrences[offset];
        }
    }

    private static int NumBlocks(long valueCount)
    {
        long blockSize = valueCount + arraySize - 1;
        return (int)(blockSize / arraySize);
    }
}

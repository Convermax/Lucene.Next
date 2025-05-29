using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class OrdinalMap : Accountable
{
    private class TermsEnumPriorityQueue : PriorityQueue<TermsEnumIndex>
    {
        internal TermsEnumPriorityQueue(int size) : base(size)
        {
        }

        protected override bool LessThan(TermsEnumIndex a, TermsEnumIndex b)
        {
            return a.CompareTermTo(b) < 0;
        }
    }

    private class SegmentMap : Accountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(SegmentMap));
        /// <summary>
        /// Build a map from an index into a sorted view of `weights` to an index into `weights`.
        /// </summary>
        private static int[] Map(long[] weights)
        {
            int[] newToOld = new int[weights.Length];
            for (int i = 0; i < weights.Length; ++i)
            {
                newToOld[i] = i;
            }

            new AnonymousInPlaceMergeSorter(this, weights).Sort(0, weights.Length);
            return newToOld;
        }

        private sealed class AnonymousInPlaceMergeSorter : InPlaceMergeSorter
        {
            protected void Swap(int i, int j)
            {
                int tmp = this.pclass.newToOld[i];
                this.pclass.newToOld[i] = this.pclass.newToOld[j];
                this.pclass.newToOld[j] = tmp;
            }

            protected int Compare(int i, int j)
            {
                // j first since we actually want higher weights first
                return Long.Compare(weights[this.pclass.newToOld[j]], weights[this.pclass.newToOld[i]]);
            }

            private readonly SegmentMap pclass;
            private readonly long[] weights;
            public AnonymousInPlaceMergeSorter(SegmentMap pclass, long[] weights)
            {
                this.pclass = pclass;
                this.weights = weights;
            }
        }

        /// <summary>
        /// Inverse the map.
        /// </summary>
        private static int[] Inverse(int[] map)
        {
            int[] inverse = new int[map.Length];
            for (int i = 0; i < map.Length; ++i)
            {
                inverse[map[i]] = i;
            }

            return inverse;
        }

        private readonly int[] newToOld, oldToNew;
        internal SegmentMap(long[] weights)
        {
            newToOld = Map(weights);
            oldToNew = Inverse(newToOld);
            if (!(Arrays.Equals(newToOld, Inverse(oldToNew))))
                Debug.Fail("Arrays.Equals(newToOld,Inverse(oldToNew))");
        }

        internal virtual int NewToOld(int segment)
        {
            return newToOld[segment];
        }

        internal virtual int OldToNew(int segment)
        {
            return oldToNew[segment];
        }

        public virtual long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(newToOld) + RamUsageEstimator.SizeOf(oldToNew);
        }
    }

    /// <summary>
    /// Create an ordinal map that uses the number of unique values of each {@link SortedDocValues}
    /// instance as a weight.
    /// </summary>
    /// <remarks>@see#build(IndexReader.CacheKey, TermsEnum[], long[], float)</remarks>
    public static OrdinalMap Build(IndexReader.CacheKey owner, SortedDocValues[] values, float acceptableOverheadRatio)
    {
        Org.Apache.Lucene.Index.TermsEnum[] subs = new Org.Apache.Lucene.Index.TermsEnum[values.Length];
        long[] weights = new long[values.Length];
        for (int i = 0; i < values.Length; ++i)
        {
            subs[i] = values[i].TermsEnum();
            weights[i] = values[i].GetValueCount();
        }

        return Build(owner, subs, weights, acceptableOverheadRatio);
    }

    /// <summary>
    /// Create an ordinal map that uses the number of unique values of each {@link SortedSetDocValues}
    /// instance as a weight.
    /// </summary>
    /// <remarks>@see#build(IndexReader.CacheKey, TermsEnum[], long[], float)</remarks>
    public static OrdinalMap Build(IndexReader.CacheKey owner, SortedSetDocValues[] values, float acceptableOverheadRatio)
    {
        Org.Apache.Lucene.Index.TermsEnum[] subs = new Org.Apache.Lucene.Index.TermsEnum[values.Length];
        long[] weights = new long[values.Length];
        for (int i = 0; i < values.Length; ++i)
        {
            subs[i] = values[i].TermsEnum();
            weights[i] = values[i].GetValueCount();
        }

        return Build(owner, subs, weights, acceptableOverheadRatio);
    }

    /// <summary>
    /// Creates an ordinal map that allows mapping ords to/from a merged space from <code>subs</code>.
    /// </summary>
    /// <param name = "owner">a cache key</param>
    /// <param name = "subs">TermsEnums that support {@link TermsEnum#ord()}. They need not be dense (e.g. can
    ///     be FilteredTermsEnums}.</param>
    /// <param name = "weights">a weight for each sub. This is ideally correlated with the number of unique
    ///     terms that each sub introduces compared to the other subs</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public static OrdinalMap Build(IndexReader.CacheKey owner, Org.Apache.Lucene.Index.TermsEnum[] subs, long[] weights, float acceptableOverheadRatio)
    {
        if (subs.Length != weights.Length)
        {
            throw new ArgumentException("subs and weights must have the same length");
        }

        // enums are not sorted, so let's sort to save memory
        SegmentMap segmentMap = new SegmentMap(weights);
        return new OrdinalMap(owner, subs, segmentMap, acceptableOverheadRatio);
    }

    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(OrdinalMap));
    /// <summary>
    /// Cache key of whoever asked for this awful thing
    /// </summary>
    public readonly IndexReader.CacheKey owner;
    // number of global ordinals
    internal readonly long valueCount;
    // globalOrd -> (globalOrd - segmentOrd) where segmentOrd is the ordinal in the first segment
    // that contains this term
    internal readonly Org.Apache.Lucene.Util.LongValues globalOrdDeltas;
    // globalOrd -> first segment container
    internal readonly Org.Apache.Lucene.Util.LongValues firstSegments;
    // for every segment, segmentOrd -> globalOrd
    internal readonly Org.Apache.Lucene.Util.LongValues[] segmentToGlobalOrds;
    // the map from/to segment ids
    internal readonly SegmentMap segmentMap;
    // ram usage
    internal readonly long ramBytesUsed;
    /// <summary>
    /// Here is how the OrdinalMap encodes the mapping from global ords to local segment ords. Assume
    /// we have the following global mapping for a doc values field: <br>
    /// bar -&gt; 0, cat -&gt; 1, dog -&gt; 2, foo -&gt; 3 <br>
    /// And our index is split into 2 segments with the following local mappings for that same doc
    /// values field: <br>
    /// Segment 0: bar -&gt; 0, foo -&gt; 1 <br>
    /// Segment 1: cat -&gt; 0, dog -&gt; 1 <br>
    /// We will then encode delta between the local and global mapping in a packed 2d array keyed by
    /// (segmentIndex, segmentOrd). So the following 2d array will be created by OrdinalMap: <br>
    /// [[0, 2], [1, 1]]
    /// 
    /// <p>The general algorithm for creating an OrdinalMap (skipping over some implementation details
    /// and optimizations) is as follows:
    /// 
    /// <p>[1] Create and populate a PQ with ({@link TermsEnum}, index) tuples where index is the
    /// position of the termEnum in an array of termEnum's sorted by descending size. The PQ itself
    /// will be ordered by {@link TermsEnum#term()}
    /// 
    /// <p>[2] We will iterate through every term in the index now. In order to do so, we will start
    /// with the first term at the top of the PQ . We keep track of a global ord, and track the
    /// difference between the global ord and {@link TermsEnum#ord()} in ordDeltas, which maps: <br>
    /// (segmentIndex, {@link TermsEnum#ord()}) -> globalTermOrdinal - {@link TermsEnum#ord()} <br>
    /// We then call {@link TermsEnum#next()} then update the PQ to iterate (remember the PQ maintains
    /// and order based on {@link TermsEnum#term()} which changes on the next() calls). If the current
    /// term exists in some other segment, the top of the queue will contain that segment. If not, the
    /// top of the queue will contain a segment with the next term in the index and the global ord will
    /// also be incremented.
    /// 
    /// <p>[3] We use some information gathered in the previous step to perform optimizations on memory
    /// usage and building time in the following steps, for more detail on those, look at the code.
    /// 
    /// <p>[4] We will then populate segmentToGlobalOrds, which maps (segmentIndex, segmentOrd) -&gt;
    /// globalOrd. Using the information we tracked in ordDeltas, we can construct this information
    /// relatively easily.
    /// </summary>
    /// <param name = "owner">For caching purposes</param>
    /// <param name = "subs">A TermsEnum[], where each index corresponds to a segment</param>
    /// <param name = "segmentMap">Provides two maps, newToOld which lists segments in descending 'weight' order
    ///     (see {@link SegmentMap} for more details) and a oldToNew map which maps each original
    ///     segment index to their position in newToOld</param>
    /// <param name = "acceptableOverheadRatio">Acceptable overhead memory usage for some packed data structures</param>
    /// <exception cref = "IOException">throws IOException</exception>
    internal OrdinalMap(IndexReader.CacheKey owner, Org.Apache.Lucene.Index.TermsEnum[] subs, SegmentMap segmentMap, float acceptableOverheadRatio)
    {
        // create the ordinal mappings by pulling a termsenum over each sub's
        // unique terms, and walking a multitermsenum over those
        this.owner = owner;
        this.segmentMap = segmentMap;
        // even though we accept an overhead ratio, we keep these ones with COMPACT
        // since they are only used to resolve values given a global ord, which is
        // slow anyway
        PackedLongValues.Builder globalOrdDeltas = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        PackedLongValues.Builder firstSegments = PackedLongValues.PackedBuilder(PackedInts.COMPACT);
        long firstSegmentBits = 0L;
        PackedLongValues.Builder[] ordDeltas = new PackedLongValues.Builder[subs.Length];
        for (int i = 0; i < ordDeltas.Length; i++)
        {
            ordDeltas[i] = PackedLongValues.MonotonicBuilder(acceptableOverheadRatio);
        }

        long[] ordDeltaBits = new long[subs.Length];
        long[] segmentOrds = new long[subs.Length];
        // Just merge-sorts by term:
        TermsEnumPriorityQueue queue = new TermsEnumPriorityQueue(subs.Length);
        for (int i = 0; i < subs.Length; i++)
        {
            TermsEnumIndex sub = new TermsEnumIndex(subs[segmentMap.NewToOld(i)], i);
            if (sub.Next() != null)
            {
                queue.Add(sub);
            }
        }

        TermsEnumIndex.TermState topState = new TermsEnumIndex.TermState();
        long globalOrd = 0;
        while (queue.Count() != 0)
        {
            TermsEnumIndex top = queue.Top();
            topState.CopyFrom(top);
            int firstSegmentIndex = int.MaxValue;
            long globalOrdDelta = long.MaxValue;
            // Advance past this term, recording the per-segment ord deltas:
            while (true)
            {
                long segmentOrd = top.termsEnum.Ord();
                long delta = globalOrd - segmentOrd;
                int segmentIndex = top.subIndex;
                // We compute the least segment where the term occurs. In case the
                // first segment contains most (or better all) values, this will
                // help save significant memory
                if (segmentIndex < firstSegmentIndex)
                {
                    firstSegmentIndex = segmentIndex;
                    globalOrdDelta = delta;
                }

                ordDeltaBits[segmentIndex] |= delta;
                // for each per-segment ord, map it back to the global term; the while loop is needed
                // in case the incoming TermsEnums don't have compact ordinals (some ordinal values
                // are skipped), which can happen e.g. with a FilteredTermsEnum:
                if (!(segmentOrds[segmentIndex] <= segmentOrd))
                    Debug.Fail("segmentOrds[segmentIndex]<=segmentOrd");
                // TODO: we could specialize this case (the while loop is not needed when the ords
                // are compact)
                do
                {
                    ordDeltas[segmentIndex].Add(delta);
                    segmentOrds[segmentIndex]++;
                }
                while (segmentOrds[segmentIndex] <= segmentOrd);
                if (top.Next() == null)
                {
                    queue.Pop();
                    if (queue.Count() == 0)
                    {
                        break;
                    }

                    top = queue.Top();
                }
                else
                {
                    top = queue.UpdateTop();
                }

                if (top.TermEquals(topState) == false)
                {
                    break;
                }
            }

            // for each unique term, just mark the first segment index/delta where it occurs
            firstSegments.Add(firstSegmentIndex);
            firstSegmentBits |= firstSegmentIndex;
            globalOrdDeltas.Add(globalOrdDelta);
            globalOrd++;
        }

        long ramBytesUsed = BASE_RAM_BYTES_USED + segmentMap.RamBytesUsed();
        this.valueCount = globalOrd;
        // If the first segment contains all of the global ords, then we can apply a small optimization
        // and hardcode the first segment indices and global ord deltas as all zeroes.
        if (ordDeltaBits.Length > 0 && ordDeltaBits[0] == 0L && firstSegmentBits == 0L)
        {
            this.firstSegments = LongValues.ZEROES;
            this.globalOrdDeltas = LongValues.ZEROES;
        }
        else
        {
            PackedLongValues packedFirstSegments = firstSegments.Build();
            PackedLongValues packedGlobalOrdDeltas = globalOrdDeltas.Build();
            this.firstSegments = packedFirstSegments;
            this.globalOrdDeltas = packedGlobalOrdDeltas;
            ramBytesUsed += packedFirstSegments.RamBytesUsed() + packedGlobalOrdDeltas.RamBytesUsed();
        }

        // ordDeltas is typically the bottleneck, so let's see what we can do to make it faster
        segmentToGlobalOrds = new Org.Apache.Lucene.Util.LongValues[subs.Length];
        ramBytesUsed += RamUsageEstimator.ShallowSizeOf(segmentToGlobalOrds);
        for (int i = 0; i < ordDeltas.Length; ++i)
        {
            PackedLongValues deltas = ordDeltas[i].Build();
            if (ordDeltaBits[i] == 0L)
            {
                // segment ords perfectly match global ordinals
                // likely in case of low cardinalities and large segments
                segmentToGlobalOrds[i] = LongValues.IDENTITY;
            }
            else
            {
                int bitsRequired = ordDeltaBits[i] < 0 ? 64 : PackedInts.BitsRequired(ordDeltaBits[i]);
                long monotonicBits = deltas.RamBytesUsed() * 8;
                long packedBits = bitsRequired * deltas.Count();
                if (deltas.Count() <= int.MaxValue && packedBits <= monotonicBits * (1 + acceptableOverheadRatio))
                {
                    // monotonic compression mostly adds overhead, let's keep the mapping in plain packed ints
                    int size = (int)(deltas.Count);
                    PackedInts.Mutable newDeltas = PackedInts.GetMutable(size, bitsRequired, acceptableOverheadRatio);
                    PackedLongValues.Iterator it = deltas.GetEnumerator();
                    for (int ord = 0; ord < size; ++ord)
                    {
                        newDeltas[ord] = it.Next();
                    }

                    if (!(it.HasNext() == false))
                        Debug.Fail("it.HasNext()==false");
                    segmentToGlobalOrds[i] = new AnonymousOrgApacheLuceneUtilLongValues(newDeltas);
                    ramBytesUsed += newDeltas.RamBytesUsed();
                }
                else
                {
                    segmentToGlobalOrds[i] = new AnonymousOrgApacheLuceneUtilLongValues1(deltas);
                    ramBytesUsed += deltas.RamBytesUsed();
                }

                ramBytesUsed += RamUsageEstimator.ShallowSizeOf(segmentToGlobalOrds[i]);
            }
        }

        this.ramBytesUsed = ramBytesUsed;
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long ord)
        {
            return ord + newDeltas[(int)(ord)];
        }

        private readonly PackedInts.Mutable newDeltas;
        public AnonymousOrgApacheLuceneUtilLongValues(PackedInts.Mutable newDeltas)
        {
            this.newDeltas = newDeltas;
        }
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues1 : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long ord)
        {
            return ord + deltas[ord];
        }

        private readonly PackedLongValues deltas;
        public AnonymousOrgApacheLuceneUtilLongValues1(PackedLongValues deltas)
        {
            this.deltas = deltas;
        }
    }

    /// <summary>
    /// Given a segment number, return a {@link LongValues} instance that maps segment ordinals to
    /// global ordinals.
    /// </summary>
    public virtual Org.Apache.Lucene.Util.LongValues GetGlobalOrds(int segmentIndex)
    {
        return segmentToGlobalOrds[segmentMap.OldToNew(segmentIndex)];
    }

    /// <summary>
    /// Given global ordinal, returns the ordinal of the first segment which contains this ordinal (the
    /// corresponding to the segment return {@link #getFirstSegmentNumber}).
    /// </summary>
    public virtual long GetFirstSegmentOrd(long globalOrd)
    {
        return globalOrd - globalOrdDeltas[globalOrd];
    }

    /// <summary>
    /// Given a global ordinal, returns the index of the first segment that contains this term.
    /// </summary>
    public virtual int GetFirstSegmentNumber(long globalOrd)
    {
        return segmentMap.NewToOld((int)(firstSegments[globalOrd]));
    }

    /// <summary>
    /// Returns the total number of unique terms in global ord space.
    /// </summary>
    public virtual long GetValueCount()
    {
        return valueCount;
    }

    public virtual long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public virtual Collection<Accountable> GetChildResources()
    {
        IList<Accountable> resources = new List();
        resources.Add(Accountables.NamedAccountable("segment map", segmentMap));
        // TODO: would be nice to return the ordinal and segment maps too, but it's not straightforward
        //  because of optimizations.
        return resources;
    }
}

using System.Text;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Facet.Ranges;

/// <summary>
/// This implementation supports requested ranges that overlap. Because of this, we use a
/// segment-tree to more efficiently aggregate counts into ranges at the end of processing. We also
/// need to worry about double-counting issues since it's possible that multiple elementary
/// intervals, although mutually-exclusive, can roll-up to the same requested range. This creates
/// some complexity with how we need to handle multi-valued documents.
/// </summary>
internal class OverlappingLongRangeCounter : LongRangeCounter
{
    /// <summary>
    /// segment tree root node
    /// </summary>
    private readonly LongRangeNode root;

    /// <summary>
    /// elementary interval boundaries used for efficient counting (bsearch to find interval)
    /// </summary>
    private readonly long[] boundaries;

    /// <summary>
    /// whether-or-not there are elementary interval counts that still need to be rolled up at the end
    /// </summary>
    private bool hasUnflushedCounts;

    // Needed only for counting single-valued docs:
    /// <summary>
    /// counts seen in each elementary interval
    /// </summary>
    private int[] singleValuedElementaryIntervalCounts;

    // Needed only for counting multi-valued docs:
    /// <summary>
    /// whether-or-not an elementary interval has seen at least one match for a single doc
    /// </summary>
    private FixedBitSet multiValuedDocElementaryIntervalHits;

    /// <summary>
    /// whether-or-not a requested range has seen at least one match for a single doc
    /// </summary>
    private FixedBitSet multiValuedDocRangeHits;

    // Used during rollup
    private int elementaryIntervalUpto;

    /// <summary>
    /// number of counted documents that haven't matched any requested ranges
    /// </summary>
    private int missingCount;

    internal OverlappingLongRangeCounter(LongRange[] ranges, int[] countBuffer) : base(countBuffer)
    {
        // Build elementary intervals:
        IList<InclusiveRange> elementaryIntervals = BuildElementaryIntervals(ranges);

        // Build binary tree on top of intervals:
        root = Split(0, elementaryIntervals.Count, elementaryIntervals);

        // Set outputs, so we know which range to output for each node in the tree:
        for (int i = 0; i < ranges.Length; i++)
        {
            root.AddOutputs(i, ranges[i]);
        }

        // Keep track of elementary interval max boundaries for bsearch:
        boundaries = new long[elementaryIntervals.Count];
        for (int i = 0; i < boundaries.Length; i++)
        {
            boundaries[i] = elementaryIntervals[i].end;
        }
    }

    internal override void StartMultiValuedDoc()
    {
        base.StartMultiValuedDoc();
        // Lazy init a bitset to track the elementary intervals we see of a multi-valued doc:
        if (multiValuedDocElementaryIntervalHits == null)
        {
            multiValuedDocElementaryIntervalHits = new FixedBitSet(boundaries.Length);
        }
        else
        {
            multiValuedDocElementaryIntervalHits.Clear();
        }
    }

    internal override bool EndMultiValuedDoc()
    {
        if (Asserts.Enabled && !(multiValuedDocElementaryIntervalHits != null))
            throw new InvalidOperationException("must call startDoc() first");

        // Short-circuit if the caller didn't specify any ranges to count:
        if (RangeCount() == 0)
        {
            return false;
        }

        // Do the rollup for this doc:

        // Lazy init a bitset to track the requested ranges seen for this multi-valued doc:
        if (multiValuedDocRangeHits == null)
        {
            multiValuedDocRangeHits = new FixedBitSet(RangeCount());
        }
        else
        {
            multiValuedDocRangeHits.Clear();
        }

        elementaryIntervalUpto = 0;
        RollupMultiValued(root);

        // Actually increment the count for each matching range, and see if the doc contributed to
        // at least one:
        bool docContributedToAtLeastOneRange = false;
        for (int i = multiValuedDocRangeHits.NextSetBit(0); i < multiValuedDocRangeHits.Length;)
        {
            Increment(i);
            docContributedToAtLeastOneRange = true;
            if (++i < multiValuedDocRangeHits.Length)
            {
                i = multiValuedDocRangeHits.NextSetBit(i);
            }
        }

        return docContributedToAtLeastOneRange;
    }

    internal override int Finish()
    {
        if (hasUnflushedCounts)
        {
            // Rollup any outstanding counts from single-valued cases:
            missingCount = 0;
            elementaryIntervalUpto = 0;
            RollupSingleValued(root, false);

            return missingCount;
        }
        else
        {
            return 0;
        }
    }

    protected override long[] Boundaries()
    {
        return boundaries;
    }

    protected override void ProcessSingleValuedHit(int elementaryIntervalNum)
    {
        ProcessSingleValuedHits(elementaryIntervalNum, 1);
    }

    protected override void ProcessSingleValuedHits(int elementaryIntervalNum, int count)
    {
        // Lazy init:
        if (singleValuedElementaryIntervalCounts == null)
        {
            singleValuedElementaryIntervalCounts = new int[boundaries.Length];
        }

        singleValuedElementaryIntervalCounts[elementaryIntervalNum] += count;
        hasUnflushedCounts = true;
    }

    protected override void ProcessMultiValuedHit(int elementaryIntervalNum)
    {
        if (Asserts.Enabled && !(multiValuedDocElementaryIntervalHits != null))
            throw new InvalidOperationException("must call startDoc() first");
        multiValuedDocElementaryIntervalHits.Set(elementaryIntervalNum);
    }

    private static LongRangeNode Split(int start, int end, IList<InclusiveRange> elementaryIntervals)
    {
        if (start == end - 1)
        {
            // leaf
            InclusiveRange range = elementaryIntervals[start];
            return new LongRangeNode(range.start, range.end, null, null, start);
        }
        else
        {
            int mid = (start + end) >>> 1;
            LongRangeNode left = Split(start, mid, elementaryIntervals);
            LongRangeNode right = Split(mid, end, elementaryIntervals);
            return new LongRangeNode(left.start, right.end, left, right, -1);
        }
    }

    /// <summary>
    /// Rolls up all the single-valued doc counts. Note that this is done once at the end of processing
    /// all documents (as part of <see cref="Finish()"/>. This is done in bulk at the end for efficiency
    /// purposes (vs. after ever document). This works only for cases where documents have a
    /// single-value. Multi-valued docs need to get rolled up after each document to ensure there's no
    /// double-counting (see <see cref="RollupMultiValued(LongRangeNode)"/>)
    /// </summary>
    private int RollupSingleValued(LongRangeNode node, bool sawOutputs)
    {
        int count;
        sawOutputs |= node.outputs != null;
        if (node.left != null)
        {
            count = RollupSingleValued(node.left, sawOutputs);
            count += RollupSingleValued(node.right, sawOutputs);
        }
        else
        {
            // Leaf:
            count = singleValuedElementaryIntervalCounts[elementaryIntervalUpto];
            elementaryIntervalUpto++;
            if (sawOutputs == false)
            {
                // This is a missing count (no output ranges were seen "above" us):
                missingCount += count;
            }
        }

        if (node.outputs != null)
        {
            foreach (IntCursor rangeIndex in node.outputs)
            {
                Increment(rangeIndex.value, count);
            }
        }

        return count;
    }

    /// <summary>
    /// Rolls up all the multi-valued doc counts. Note that this is done at the end of each document
    /// (as part of <see cref="EndMultiValuedDoc()"/>). All of the counts contributed by a single document
    /// get rolled up into the appropriate ranges in this step. It must be done after each document so
    /// that counts don't get double-counted, and so we know whether-or-not an individual doc actually
    /// contributed to any of the user-requested ranges.
    /// </summary>
    private bool RollupMultiValued(LongRangeNode node)
    {
        bool containedHit;
        if (node.left != null)
        {
            containedHit = RollupMultiValued(node.left);
            containedHit |= RollupMultiValued(node.right);
        }
        else
        {
            // Leaf:
            containedHit = multiValuedDocElementaryIntervalHits.Get(elementaryIntervalUpto);
            elementaryIntervalUpto++;
        }

        if (containedHit && node.outputs != null)
        {
            foreach (IntCursor rangeIndex in node.outputs)
            {
                multiValuedDocRangeHits.Set(rangeIndex.value);
            }
        }

        return containedHit;
    }

    private static IList<InclusiveRange> BuildElementaryIntervals(LongRange[] ranges)
    {
        // Maps all range inclusive endpoints to int flags; 1
        // = start of interval, 2 = end of interval.  We need to
        // track the start vs end case separately because if a
        // given point is both, then it must be its own
        // elementary interval:
        LongIntHashMap endsMap = new LongIntHashMap();

        endsMap.Put(long.MinValue, 1);
        endsMap.Put(long.MaxValue, 2);

        foreach (LongRange range in ranges)
        {
            int index = endsMap.IndexOf(range.Min);
            if (index < 0)
            {
                endsMap.IndexInsert(index, range.Min, 1);
            }
            else
            {
                endsMap.IndexReplace(index, endsMap.IndexGet(index) | 1);
            }

            index = endsMap.IndexOf(range.Max);
            if (index < 0)
            {
                endsMap.IndexInsert(index, range.Max, 2);
            }
            else
            {
                endsMap.IndexReplace(index, endsMap.IndexGet(index) | 2);
            }
        }

        LongArrayList endsList = new LongArrayList(endsMap.Count);
        endsList.AddAll(endsMap.Keys);
        Arrays.Sort(endsList.buffer, 0, endsList.Count);

        // Build elementaryIntervals (a 1D Venn diagram):
        IList<InclusiveRange> elementaryIntervals = new List<InclusiveRange>();
        int upto = 1;
        long v = endsList.Get(0);
        long prev;
        if (endsMap.Get(v) == 3)
        {
            elementaryIntervals.Add(new InclusiveRange(v, v));
            prev = v + 1;
        }
        else
        {
            prev = v;
        }

        while (upto < endsList.Count)
        {
            v = endsList.Get(upto);
            int flags = endsMap.Get(v);
            if (flags == 3)
            {
                // This point is both an end and a start; we need to
                // separate it:
                if (v > prev)
                {
                    elementaryIntervals.Add(new InclusiveRange(prev, v - 1));
                }

                elementaryIntervals.Add(new InclusiveRange(v, v));
                prev = v + 1;
            }
            else if (flags == 1)
            {
                // This point is only the start of an interval;
                // attach it to next interval:
                if (v > prev)
                {
                    elementaryIntervals.Add(new InclusiveRange(prev, v - 1));
                }

                prev = v;
            }
            else
            {
                if (Asserts.Enabled && !(flags == 2))
                    throw new InvalidOperationException("flags==2");
                // This point is only the end of an interval; attach
                // it to last interval:
                elementaryIntervals.Add(new InclusiveRange(prev, v));
                prev = v + 1;
            }

            upto++;
        }

        return elementaryIntervals;
    }

    /// <summary>
    /// Holds one node of the segment tree.
    /// </summary>
    public sealed class LongRangeNode
    {
        internal readonly LongRangeNode left;
        internal readonly LongRangeNode right;

        // Our range, inclusive:
        internal readonly long start;
        internal readonly long end;

        // If we are a leaf, the index into elementary ranges that we point to:
        internal readonly int elementaryIntervalIndex;

        // Which range indices to output when a query goes
        // through this node:
        internal IntArrayList outputs;

        public LongRangeNode(long start, long end, LongRangeNode left, LongRangeNode right, int elementaryIntervalIndex)
        {
            this.start = start;
            this.end = end;
            this.left = left;
            this.right = right;
            this.elementaryIntervalIndex = elementaryIntervalIndex;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            ToString(sb, 0);
            return sb.ToString();
        }

        internal static void Indent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++)
            {
                sb.Append("  ");
            }
        }

        /// <summary>
        /// Recursively assigns range outputs to each node.
        /// </summary>
        internal void AddOutputs(int index, LongRange range)
        {
            if (start >= range.Min && end <= range.Max)
            {
                // Our range is fully included in the incoming
                // range; add to our output list:
                if (outputs == null)
                {
                    outputs = new IntArrayList();
                }

                outputs.Add(index);
            }
            else if (left != null)
            {
                if (Asserts.Enabled && !(right != null))
                    throw new InvalidOperationException("right!=null");
                // The children partition this node, so only descend into intersecting children.
                if (range.Min <= left.end)
                {
                    left.AddOutputs(index, range);
                }

                if (range.Max >= right.start)
                {
                    right.AddOutputs(index, range);
                }
            }
        }

        internal void ToString(StringBuilder sb, int depth)
        {
            Indent(sb, depth);
            if (left == null)
            {
                if (Asserts.Enabled && !(right == null))
                    throw new InvalidOperationException("right==null");
                sb.Append("leaf: ").Append(start).Append(" to ").Append(end);
            }
            else
            {
                sb.Append("node: ").Append(start).Append(" to ").Append(end);
            }

            if (outputs != null)
            {
                sb.Append(" outputs=");
                sb.Append(outputs);
            }

            sb.Append('\n');

            if (left != null)
            {
                if (Asserts.Enabled && !(right != null))
                    throw new InvalidOperationException("right!=null");
                left.ToString(sb, depth + 1);
                right.ToString(sb, depth + 1);
            }
        }
    }
}

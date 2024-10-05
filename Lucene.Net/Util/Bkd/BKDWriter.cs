using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Util.ArrayUtil;
using static Lucene.Util.Bkd.BKDUtil;
using Lucene.Util.Packed;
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

namespace Lucene.Util.Bkd;
public class BKDWriter : IDisposable
{
    public static readonly string CODEC_NAME = "BKD";
    // version used by Lucene 7.0
    public static readonly int VERSION_START = 4;
    // public static final int VERSION_CURRENT = VERSION_START;
    public static readonly int VERSION_LEAF_STORES_BOUNDS = 5;
    public static readonly int VERSION_SELECTIVE_INDEXING = 6;
    public static readonly int VERSION_LOW_CARDINALITY_LEAVES = 7;
    public static readonly int VERSION_META_FILE = 9;
    public static readonly int VERSION_VECTORIZE_BPV24_AND_INTRODUCE_BPV21 = 10;
    public static readonly int VERSION_CURRENT = VERSION_VECTORIZE_BPV24_AND_INTRODUCE_BPV21;
    /// <summary>
    /// Number of splits before we compute the exact bounding box of an inner node.
    /// </summary>
    private static readonly int SPLITS_BEFORE_EXACT_BOUNDS = 4;
    /// <summary>
    /// Default maximum heap to use, before spilling to (slower) disk
    /// </summary>
    public static readonly float DEFAULT_MAX_MB_SORT_IN_HEAP = 16.0F;
    /// <summary>
    /// BKD tree configuration
    /// </summary>
    protected readonly BKDConfig config;
    private readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
    private readonly Lucene.Util.Bkd.BKDUtil.ByteArrayPredicate equalsPredicate;
    private readonly Lucene.Util.ArrayUtil.ByteArrayComparator commonPrefixComparator;
    internal readonly TrackingDirectoryWrapper tempDir;
    internal readonly string tempFileNamePrefix;
    internal readonly double maxMBSortInHeap;
    internal readonly int version;
    internal readonly byte[] scratchDiff;
    internal readonly byte[] scratch;
    internal readonly BytesRef scratchBytesRef1 = new BytesRef();
    internal readonly BytesRef scratchBytesRef2 = new BytesRef();
    internal readonly int[] commonPrefixLengths;
    protected readonly FixedBitSet docsSeen;
    private PointWriter pointWriter;
    private bool finished;
    private Lucene.Store.IndexOutput tempInput;
    private readonly int maxPointsSortInHeap;
    /// <summary>
    /// Minimum per-dim values, packed
    /// </summary>
    protected readonly byte[] minPackedValue;
    /// <summary>
    /// Maximum per-dim values, packed
    /// </summary>
    protected readonly byte[] maxPackedValue;
    protected long pointCount;
    /// <summary>
    /// An upper bound on how many points the caller will add (includes deletions)
    /// </summary>
    private readonly long totalPointCount;
    private readonly int maxDoc;
    private readonly DocIdsWriter docIdsWriter;
    public BKDWriter(int maxDoc, Lucene.Store.Directory tempDir, string tempFileNamePrefix, BKDConfig config, double maxMBSortInHeap, long totalPointCount) : this(maxDoc, tempDir, tempFileNamePrefix, config, maxMBSortInHeap, totalPointCount, BKDWriter.VERSION_CURRENT)
    {
    }

    /// <summary>
    /// This ctor should be only used for testing with older versions.
    /// </summary>
    public BKDWriter(int maxDoc, Lucene.Store.Directory tempDir, string tempFileNamePrefix, BKDConfig config, double maxMBSortInHeap, long totalPointCount, int version)
    {
        if (version < VERSION_START || version > VERSION_CURRENT)
        {
            throw new ArgumentException("Version out of range: " + version);
        }

        this.version = version;
        VerifyParams(maxMBSortInHeap, totalPointCount);
        // We use tracking dir to deal with removing files on exception, so each place that
        // creates temp files doesn't need crazy try/finally/sucess logic:
        this.tempDir = new TrackingDirectoryWrapper(tempDir);
        this.tempFileNamePrefix = tempFileNamePrefix;
        this.maxMBSortInHeap = maxMBSortInHeap;
        this.totalPointCount = totalPointCount;
        this.maxDoc = maxDoc;
        this.config = config;
        this.comparator = ArrayUtil.GetUnsignedComparator(config.BytesPerDim());
        this.equalsPredicate = BKDUtil.GetEqualsPredicate(config.BytesPerDim());
        this.commonPrefixComparator = BKDUtil.GetPrefixLengthComparator(config.BytesPerDim());
        docsSeen = new FixedBitSet(maxDoc);
        scratchDiff = new byte[config.BytesPerDim()];
        scratch = new byte[config.PackedBytesLength()];
        commonPrefixLengths = new int[config.NumDims()];
        minPackedValue = new byte[config.PackedIndexBytesLength()];
        maxPackedValue = new byte[config.PackedIndexBytesLength()];
        // Maximum number of points we hold in memory at any time
        maxPointsSortInHeap = (int)(((maxMBSortInHeap * 1024 * 1024) / (config.BytesPerDoc())));
        docIdsWriter = new DocIdsWriter(config.MaxPointsInLeafNode(), version);
        // Finally, we must be able to hold at least the leaf node in heap during build:
        if (maxPointsSortInHeap < config.MaxPointsInLeafNode())
        {
            throw new ArgumentException("maxMBSortInHeap=" + maxMBSortInHeap + " only allows for maxPointsSortInHeap=" + maxPointsSortInHeap + ", but this is less than maxPointsInLeafNode=" + config.MaxPointsInLeafNode() + "; " + "either increase maxMBSortInHeap or decrease maxPointsInLeafNode");
        }
    }

    private static void VerifyParams(double maxMBSortInHeap, long totalPointCount)
    {
        if (maxMBSortInHeap < 0.0)
        {
            throw new ArgumentException("maxMBSortInHeap must be >= 0.0 (got: " + maxMBSortInHeap + ")");
        }

        if (totalPointCount < 0)
        {
            throw new ArgumentException("totalPointCount must be >=0 (got: " + totalPointCount + ")");
        }
    }

    private void InitPointWriter()
    {
        if (!(pointWriter == null))
            Debug.Fail("Point writer is already initialized");
        // Total point count is an estimation but the final point count must be equal or lower to that
        // number.
        if (totalPointCount > maxPointsSortInHeap)
        {
            pointWriter = new OfflinePointWriter(config, tempDir, tempFileNamePrefix, "spill", 0);
            tempInput = ((OfflinePointWriter)(pointWriter)).@out;
        }
        else
        {
            pointWriter = new HeapPointWriter(config, checked((int)totalPointCount));
        }
    }

    public virtual void Add(byte[] packedValue, int docID)
    {
        if (packedValue.Length != config.PackedBytesLength())
        {
            throw new ArgumentException("packedValue should be length=" + config.PackedBytesLength() + " (got: " + packedValue.Length + ")");
        }

        if (pointCount >= totalPointCount)
        {
            throw new InvalidOperationException("totalPointCount=" + totalPointCount + " was passed when we were created, but we just hit " + (pointCount + 1) + " values");
        }

        if (pointCount == 0)
        {
            InitPointWriter();
            Array.Copy(packedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(packedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength());
        }
        else
        {
            for (int dim = 0; dim < config.NumIndexDims(); dim++)
            {
                int offset = dim * config.BytesPerDim();
                if (comparator.Compare(packedValue, offset, minPackedValue, offset) < 0)
                {
                    Array.Copy(packedValue, offset, minPackedValue, offset, config.BytesPerDim());
                }
                else if (comparator.Compare(packedValue, offset, maxPackedValue, offset) > 0)
                {
                    Array.Copy(packedValue, offset, maxPackedValue, offset, config.BytesPerDim());
                }
            }
        }

        pointWriter.Append(packedValue, docID);
        pointCount++;
        docsSeen.Set(docID);
    }

    private class MergeReader
    {
        private readonly PointValues.PointTree pointTree;
        private readonly int packedBytesLength;
        private readonly MergeState.DocMap docMap;
        private readonly MergeIntersectsVisitor mergeIntersectsVisitor;
        /// <summary>
        /// Which doc in this block we are up to
        /// </summary>
        private int docBlockUpto;
        /// <summary>
        /// Current doc ID
        /// </summary>
        public int docID;
        /// <summary>
        /// Current packed value
        /// </summary>
        public readonly byte[] packedValue;
        public MergeReader(PointValues pointValues, MergeState.DocMap docMap)
        {
            this.packedBytesLength = pointValues.GetBytesPerDimension() * pointValues.GetNumDimensions();
            this.pointTree = pointValues.GetPointTree();
            this.mergeIntersectsVisitor = new MergeIntersectsVisitor(packedBytesLength);
            // move to first child of the tree and collect docs
            while (pointTree.MoveToChild())
            {
            }

            pointTree.VisitDocValues(mergeIntersectsVisitor);
            this.docMap = docMap;
            this.packedValue = new byte[packedBytesLength];
        }

        public virtual bool Next()
        {
            // System.out.println("MR.next this=" + this);
            while (true)
            {
                if (docBlockUpto == mergeIntersectsVisitor.docsInBlock)
                {
                    if (CollectNextLeaf() == false)
                    {
                        if (!(mergeIntersectsVisitor.docsInBlock == 0))
                            Debug.Fail("mergeIntersectsVisitor.docsInBlock==0");
                        return false;
                    }

                    if (!(mergeIntersectsVisitor.docsInBlock > 0))
                        Debug.Fail("mergeIntersectsVisitor.docsInBlock>0");
                    docBlockUpto = 0;
                }

                int index = docBlockUpto++;
                int oldDocID = mergeIntersectsVisitor.docIDs[index];
                int mappedDocID;
                if (docMap == null)
                {
                    mappedDocID = oldDocID;
                }
                else
                {
                    mappedDocID = docMap[oldDocID];
                }

                if (mappedDocID != -1)
                {
                    // Not deleted!
                    docID = mappedDocID;
                    Array.Copy(mergeIntersectsVisitor.packedValues, index * packedBytesLength, packedValue, 0, packedBytesLength);
                    return true;
                }
            }
        }

        private bool CollectNextLeaf()
        {
            if (!(pointTree.MoveToChild() == false))
                Debug.Fail("pointTree.MoveToChild()==false");
            mergeIntersectsVisitor.Reset();
            do
            {
                if (pointTree.MoveToSibling())
                {
                    // move to first child of this node and collect docs
                    while (pointTree.MoveToChild())
                    {
                    }

                    pointTree.VisitDocValues(mergeIntersectsVisitor);
                    return true;
                }
            }
            while (pointTree.MoveToParent());
            return false;
        }
    }

    private class MergeIntersectsVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        internal int docsInBlock = 0;
        internal byte[] packedValues;
        internal int[] docIDs;
        private readonly int packedBytesLength;
        internal MergeIntersectsVisitor(int packedBytesLength)
        {
            this.docIDs = new int[0];
            this.packedValues = new byte[0];
            this.packedBytesLength = packedBytesLength;
        }

        internal virtual void Reset()
        {
            docsInBlock = 0;
        }

        public virtual void Grow(int count)
        {
            if (!(docsInBlock == 0))
                Debug.Fail("docsInBlock==0");
            if (docIDs.Length < count)
            {
                docIDs = ArrayUtil.Grow(docIDs, count);
                int packedValuesSize = checked((int)(docIDs.Length * (long)(packedBytesLength)));
                if (packedValuesSize > ArrayUtil.MAX_ARRAY_LENGTH)
                {
                    throw new InvalidOperationException("array length must be <= to " + ArrayUtil.MAX_ARRAY_LENGTH + " but was: " + packedValuesSize);
                }

                packedValues = ArrayUtil.GrowExact(packedValues, packedValuesSize);
            }
        }

        public virtual void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public virtual void Visit(int docID, byte[] packedValue)
        {
            Array.Copy(packedValue, 0, packedValues, docsInBlock * packedBytesLength, packedBytesLength);
            docIDs[docsInBlock++] = docID;
        }

        public virtual Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    private static IComparer<MergeReader> MergeComparator(int bytesPerDim)
    {
        Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(bytesPerDim);
        return ((IComparer<MergeReader>)(((a, b) =>
        {
            if (!(a != b))
                Debug.Fail("a!=b");
            return comparator.Compare(a.packedValue, 0, b.packedValue, 0);
        }))).ThenComparingInt(((mr) => mr.docID)); // Tie break by sorting smaller docIDs earlier
    }

    /// <summary>
    /// flat representation of a kd-tree
    /// </summary>
    private interface BKDTreeLeafNodes
    {
        /// <summary>
        /// number of leaf nodes
        /// </summary>
        int NumLeaves();
        /// <summary>
        /// pointer to the leaf node previously written. Leaves are order from left to right, so leaf at
        /// {@code index} 0 is the leftmost leaf and the leaf at {@code numleaves()} -1 is the rightmost
        /// leaf
        /// </summary>
        long GetLeafLP(int index);
        /// <summary>
        /// split value between two leaves. The split value at position n corresponds to the leaves at (n
        /// -1) and n.
        /// </summary>
        BytesRef GetSplitValue(int index);
        /// <summary>
        /// split dimension between two leaves. The split dimension at position n corresponds to the
        /// leaves at (n -1) and n.
        /// </summary>
        int GetSplitDimension(int index);
    }

    /// <summary>
    /// Write a field from a {@link MutablePointTree}. This way of writing points is faster than
    /// regular writes with {@link BKDWriter#add} since there is opportunity for reordering points
    /// before writing them to disk. This method does not use transient disk in order to reorder
    /// points.
    /// </summary>
    public virtual IORunnable WriteField(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut, string fieldName, MutablePointTree reader)
    {
        if (config.NumDims() == 1)
        {
            return WriteField1Dim(metaOut, indexOut, dataOut, fieldName, reader);
        }
        else
        {
            return WriteFieldNDims(metaOut, indexOut, dataOut, fieldName, reader);
        }
    }

    private void ComputePackedValueBounds(MutablePointTree values, int from, int to, byte[] minPackedValue, byte[] maxPackedValue, BytesRef scratch)
    {
        if (from == to)
        {
            return;
        }

        values.GetValue(from, scratch);
        Array.Copy(scratch.bytes, scratch.offset, minPackedValue, 0, config.PackedIndexBytesLength());
        Array.Copy(scratch.bytes, scratch.offset, maxPackedValue, 0, config.PackedIndexBytesLength());
        for (int i = from + 1; i < to; ++i)
        {
            values.GetValue(i, scratch);
            for (int dim = 0; dim < config.NumIndexDims(); dim++)
            {
                int startOffset = dim * config.BytesPerDim();
                int endOffset = startOffset + config.BytesPerDim();
                if (DummyArrays.CompareUnsigned(scratch.bytes, scratch.offset + startOffset, scratch.offset + endOffset, minPackedValue, startOffset, endOffset) < 0)
                {
                    Array.Copy(scratch.bytes, scratch.offset + startOffset, minPackedValue, startOffset, config.BytesPerDim());
                }
                else if (DummyArrays.CompareUnsigned(scratch.bytes, scratch.offset + startOffset, scratch.offset + endOffset, maxPackedValue, startOffset, endOffset) > 0)
                {
                    Array.Copy(scratch.bytes, scratch.offset + startOffset, maxPackedValue, startOffset, config.BytesPerDim());
                }
            }
        }
    }

    /* In the 2+D case, we recursively pick the split dimension, compute the
     * median value and partition other values around it. */
    private IORunnable WriteFieldNDims(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut, string fieldName, MutablePointTree values)
    {
        if (pointCount != 0)
        {
            throw new InvalidOperationException("cannot mix add and writeField");
        }

        // Catch user silliness:
        if (finished == true)
        {
            throw new InvalidOperationException("already finished");
        }

        // Mark that we already finished:
        finished = true;
        pointCount = values.Size();
        if (pointCount == 0)
        {
            return null;
        }

        int numLeaves = Math.ToIntExact((pointCount + config.MaxPointsInLeafNode() - 1) / config.MaxPointsInLeafNode());
        int numSplits = numLeaves - 1;
        CheckMaxLeafNodeCount(numLeaves);
        byte[] splitPackedValues = new byte[Math.MultiplyExact(numSplits, config.BytesPerDim())];
        byte[] splitDimensionValues = new byte[numSplits];
        long[] leafBlockFPs = new long[numLeaves];
        // compute the min/max for this slice
        ComputePackedValueBounds(values, 0, checked((int)pointCount), minPackedValue, maxPackedValue, scratchBytesRef1);
        for (int i = 0; i < checked((int)pointCount); ++i)
        {
            docsSeen.Set(values.GetDocID(i));
        }

        long dataStartFP = dataOut.GetFilePointer();
        int[] parentSplits = new int[config.NumIndexDims()];
        Build(0, numLeaves, values, 0, Math.ToIntExact(pointCount), dataOut, minPackedValue.Clone(), maxPackedValue.Clone(), parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, new int[config.MaxPointsInLeafNode()]);
        if (!(DummyArrays.Equals(parentSplits, new int[config.NumIndexDims()])))
            Debug.Fail("DummyArrays.Equals(parentSplits,newint[config.NumIndexDims()])");
        scratchBytesRef1.length = config.BytesPerDim();
        scratchBytesRef1.bytes = splitPackedValues;
        Lucene.Util.LongValues leafFPLongValues = new AnonymousLuceneUtilLongValues(leafBlockFPs);
        return MakeWriter(metaOut, indexOut, splitDimensionValues, leafFPLongValues, leafBlockFPs.Length, dataStartFP);
    }

    private sealed class AnonymousLuceneUtilLongValues : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return leafBlockFPs[(int)(index)];
        }

        private readonly long[] leafBlockFPs;
        public AnonymousLuceneUtilLongValues(long[] leafBlockFPs)
        {
            this.leafBlockFPs = leafBlockFPs;
        }
    }

    /* In the 1D case, we can simply sort points in ascending order and use the
     * same writing logic as we use at merge time. */
    private IORunnable WriteField1Dim(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut, string fieldName, MutablePointTree reader)
    {
        MutablePointTreeReaderUtils.Sort(config, maxDoc, reader, 0, checked((int)reader.Size()));
        OneDimensionBKDWriter oneDimWriter = new OneDimensionBKDWriter(metaOut, indexOut, dataOut);
        reader.VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(oneDimWriter));
        return oneDimWriter.Finish();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private OneDimensionBKDWriter oneDimWriter;

        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor(OneDimensionBKDWriter oneDimWriter)
        {
            this.oneDimWriter = oneDimWriter;
        }

        public void Visit(int docID, byte[] packedValue)
        {
            oneDimWriter.Add(packedValue, docID);
        }

        public void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    /// <summary>
    /// More efficient bulk-add for incoming {@link PointValues}s. This does a merge sort of the
    /// already sorted values and currently only works when numDims==1. This returns -1 if all
    /// documents containing dimensional values were deleted.
    /// </summary>
    public virtual IORunnable Merge(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut, IList<MergeState.DocMap> docMaps, IList<PointValues> readers)
    {
        if (!(docMaps == null || readers.Count == docMaps.Count))
            Debug.Fail("docMaps==null||readers.Count==docMaps.Count");
        PriorityQueue<MergeReader> queue = PriorityQueue.UsingComparator(readers.Count, MergeComparator(config.BytesPerDim()));
        for (int i = 0; i < readers.Count; i++)
        {
            PointValues pointValues = readers[i];
            if (!(pointValues.GetNumDimensions() == config.NumDims() && pointValues.GetBytesPerDimension() == config.BytesPerDim() && pointValues.GetNumIndexDimensions() == config.NumIndexDims()))
                Debug.Fail("pointValues.GetNumDimensions()==config.NumDims()&&pointValues.GetBytesPerDimension()==config.BytesPerDim()&&pointValues.GetNumIndexDimensions()==config.NumIndexDims()");
            MergeState.DocMap docMap;
            if (docMaps == null)
            {
                docMap = null;
            }
            else
            {
                docMap = docMaps[i];
            }

            MergeReader reader = new MergeReader(pointValues, docMap);
            if (reader.Next())
            {
                queue.Add(reader);
            }
        }

        OneDimensionBKDWriter oneDimWriter = new OneDimensionBKDWriter(metaOut, indexOut, dataOut);
        while (queue.Count() != 0)
        {
            MergeReader reader = queue.Top();
            oneDimWriter.Add(reader.packedValue, reader.docID);
            if (reader.Next())
            {
                queue.UpdateTop();
            }
            else
            {
                // This segment was exhausted
                queue.Pop();
            }
        }

        return oneDimWriter.Finish();
    }

    private class OneDimensionBKDWriter
    {
        internal readonly Lucene.Store.IndexOutput metaOut, indexOut, dataOut;
        internal readonly long dataStartFP;
        private readonly PackedLongValues.Builder leafBlockFPs = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        internal readonly FixedLengthBytesRefArray leafBlockStartValues = new FixedLengthBytesRefArray(this.pclass.config.PackedIndexBytesLength());
        internal readonly byte[] leafValues = new byte[this.pclass.config.MaxPointsInLeafNode() * this.pclass.config.PackedBytesLength()];
        internal readonly int[] leafDocs = new int[this.pclass.config.MaxPointsInLeafNode()];
        private long valueCount;
        private int leafCount;
        private int leafCardinality;
        internal OneDimensionBKDWriter(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut)
        {
            if (this.pclass.config.NumIndexDims() != 1)
            {
                throw new NotSupportedException("config.numIndexDims() must be 1 but got " + this.pclass.config.NumIndexDims());
            }

            if (this.pclass.pointCount != 0)
            {
                throw new InvalidOperationException("cannot mix add and merge");
            }

            // Catch user silliness:
            if (this.pclass.finished == true)
            {
                throw new InvalidOperationException("already finished");
            }

            this.pclass.// Mark that we already finished:
            finished = true;
            this.metaOut = metaOut;
            this.indexOut = indexOut;
            this.dataOut = dataOut;
            this.dataStartFP = dataOut.GetFilePointer();
            lastPackedValue = new byte[this.pclass.config.packedBytesLength];
            leafValues = new byte[this.pclass.config.maxPointsInLeafNode * this.pclass.config.packedBytesLength];
            leafDocs = new int[this.pclass.config.maxPointsInLeafNode];
        }

        // for asserts
        internal readonly byte[] lastPackedValue;
        private int lastDocID;
        internal virtual void Add(byte[] packedValue, int docID)
        {
            if (!(ValueInOrder(this.pclass.config, valueCount + leafCount, 0, lastPackedValue, packedValue, 0, docID, lastDocID)))
                Debug.Fail("ValueInOrder(config,valueCount+leafCount,0,lastPackedValue,packedValue,0,docID,lastDocID)");
            if (leafCount == 0 || this.pclass.equalsPredicate.Test(leafValues, (leafCount - 1) * this.pclass.config.BytesPerDim(), packedValue, 0) == false)
            {
                leafCardinality++;
            }

            Array.Copy(packedValue, 0, leafValues, leafCount * this.pclass.config.PackedBytesLength(), this.pclass.config.PackedBytesLength());
            leafDocs[leafCount] = docID;
            this.pclass.docsSeen.Set(docID);
            leafCount++;
            if (valueCount + leafCount > this.pclass.totalPointCount)
            {
                throw new InvalidOperationException("totalPointCount=" + this.pclass.totalPointCount + " was passed when we were created, but we just hit " + (valueCount + leafCount) + " values");
            }

            if (leafCount == this.pclass.config.MaxPointsInLeafNode())
            {
                // We write a block once we hit exactly the max count ... this is different from
                // when we write N > 1 dimensional points where we write between max/2 and max per leaf
                // block
                WriteLeafBlock(leafCardinality);
                leafCardinality = 0;
                leafCount = 0;
            }

            // only assign when asserts are enabled
            if (!((lastDocID = docID) >= 0))
                Debug.Fail("(lastDocID=docID)>=0");
        }

        public virtual IORunnable Finish()
        {
            if (leafCount > 0)
            {
                WriteLeafBlock(leafCardinality);
                leafCardinality = 0;
                leafCount = 0;
            }

            if (valueCount == 0)
            {
                return null;
            }

            this.pclass.pointCount = valueCount;
            this.pclass.scratchBytesRef1.length = this.pclass.config.PackedIndexBytesLength();
            this.pclass.scratchBytesRef1.offset = 0;
            if (!(leafBlockStartValues.Count() + 1 == leafBlockFPs.Count()))
                Debug.Fail("leafBlockStartValues.Count+1==leafBlockFPs.Count");
            Lucene.Util.LongValues leafFPLongValues = leafBlockFPs.Build();
            BKDTreeLeafNodes leafNodes = new AnonymousBKDTreeLeafNodes(this, leafFPLongValues);
            return (() =>
            {
                WriteIndex(metaOut, indexOut, config.MaxPointsInLeafNode(), leafNodes, dataStartFP);
            });
        }

        private sealed class AnonymousBKDTreeLeafNodes : BKDTreeLeafNodes
        {
            public long GetLeafLP(int index)
            {
                return leafFPLongValues[index];
            }

            public BytesRef GetSplitValue(int index)
            {
                return this.pclass.leafBlockStartValues.Get(this.pclass.pclass.scratchBytesRef1, index);
            }

            public int GetSplitDimension(int index)
            {
                return 0;
            }

            public int NumLeaves()
            {
                return Math.ToIntExact(this.pclass.leafBlockFPs.Count);
            }

            private readonly OneDimensionBKDWriter pclass;
            private readonly Lucene.Util.LongValues leafFPLongValues;
            public AnonymousBKDTreeLeafNodes(OneDimensionBKDWriter pclass, Lucene.Util.LongValues leafFPLongValues)
            {
                this.pclass = pclass;
                this.leafFPLongValues = leafFPLongValues;
            }
        }

        private void WriteLeafBlock(int leafCardinality)
        {
            if (!(leafCount != 0))
                Debug.Fail("leafCount!=0");
            if (valueCount == 0)
            {
                Array.Copy(leafValues, 0, this.pclass.minPackedValue, 0, this.pclass.config.PackedIndexBytesLength());
            }

            Array.Copy(leafValues, (leafCount - 1) * this.pclass.config.PackedBytesLength(), this.pclass.maxPackedValue, 0, this.pclass.config.PackedIndexBytesLength());
            valueCount += leafCount;
            if (leafBlockFPs.Count() > 0)
            {
                this.pclass.// Save the first (minimum) value in each leaf block except the first, to build the split
                // value index in the end:
                scratchBytesRef1.bytes = leafValues;
                this.pclass.scratchBytesRef1.offset = 0;
                this.pclass.scratchBytesRef1.length = this.pclass.config.PackedIndexBytesLength();
                leafBlockStartValues.Append(this.pclass.scratchBytesRef1);
            }

            leafBlockFPs.Add(dataOut.GetFilePointer());
            CheckMaxLeafNodeCount(Math.ToIntExact(leafBlockFPs.Count));
            this.pclass.// Find per-dim common prefix:
            commonPrefixLengths[0] = this.pclass.commonPrefixComparator.Compare(leafValues, 0, leafValues, (leafCount - 1) * this.pclass.config.PackedBytesLength());
            this.pclass.WriteLeafBlockDocs(dataOut, leafDocs, 0, leafCount);
            this.pclass.WriteCommonPrefixes(dataOut, this.pclass.commonPrefixLengths, leafValues);
            this.pclass.scratchBytesRef1.length = this.pclass.config.PackedBytesLength();
            this.pclass.scratchBytesRef1.bytes = leafValues;
            IntFunction<BytesRef> packedValues = ((i) =>
            {
                scratchBytesRef1.offset = config.PackedBytesLength() * i;
                return scratchBytesRef1;
            });
            if (!(ValuesInOrderAndBounds(this.pclass.config, leafCount, 0, ArrayUtil.CopyOfSubArray(leafValues, 0, this.pclass.config.PackedBytesLength()), ArrayUtil.CopyOfSubArray(leafValues, (leafCount - 1) * this.pclass.config.PackedBytesLength(), leafCount * this.pclass.config.PackedBytesLength()), packedValues, leafDocs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(config,leafCount,0,ArrayUtil.CopyOfSubArray(leafValues,0,config.PackedBytesLength()),ArrayUtil.CopyOfSubArray(leafValues,(leafCount-1)*config.PackedBytesLength(),leafCount*config.PackedBytesLength()),packedValues,leafDocs,0)");
            this.pclass.WriteLeafBlockPackedValues(dataOut, this.pclass.commonPrefixLengths, leafCount, 0, packedValues, leafCardinality);
        }

        private readonly BKDWriter pclass;
    }

    private int GetNumLeftLeafNodes(int numLeaves)
    {
        if (!(numLeaves > 1))
            Debug.Fail("getNumLeftLeaveNodes() called with " + numLeaves);
        // return the level that can be filled with this number of leaves
        int lastFullLevel = 31 - Integer.NumberOfLeadingZeros(numLeaves);
        // how many leaf nodes are in the full level
        int leavesFullLevel = 1 << lastFullLevel;
        // half of the leaf nodes from the full level goes to the left
        int numLeftLeafNodes = leavesFullLevel / 2;
        // leaf nodes that do not fit in the full level
        int unbalancedLeafNodes = numLeaves - leavesFullLevel;
        // distribute unbalanced leaf nodes
        numLeftLeafNodes += Math.Min(unbalancedLeafNodes, numLeftLeafNodes);
        // we should always place unbalanced leaf nodes on the left
        if (!(numLeftLeafNodes >= numLeaves - numLeftLeafNodes && numLeftLeafNodes <= 2L * (numLeaves - numLeftLeafNodes)))
            Debug.Fail("numLeftLeafNodes>=numLeaves-numLeftLeafNodes&&numLeftLeafNodes<=2L*(numLeaves-numLeftLeafNodes)");
        return numLeftLeafNodes;
    }

    private void CheckMaxLeafNodeCount(int numLeaves)
    {
        if (config.BytesPerDim() * (long)(numLeaves) > ArrayUtil.MAX_ARRAY_LENGTH)
        {
            throw new InvalidOperationException("too many nodes; increase config.maxPointsInLeafNode() (currently " + config.MaxPointsInLeafNode() + ") and reindex");
        }
    }

    /// <summary>
    /// Writes the BKD tree to the provided {@link IndexOutput}s and returns a {@link Runnable} that
    /// writes the index of the tree if at least one point has been added, or {@code null} otherwise.
    /// </summary>
    public virtual IORunnable Finish(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, Lucene.Store.IndexOutput dataOut)
    {
        // System.out.println("\nBKDTreeWriter.finish pointCount=" + pointCount + " out=" + out + "
        // heapWriter=" + heapPointWriter);
        // TODO: specialize the 1D case?  it's much faster at indexing time (no partitioning on
        // recurse...)
        // Catch user silliness:
        if (finished == true)
        {
            throw new InvalidOperationException("already finished");
        }

        if (pointCount == 0)
        {
            return null;
        }

        // mark as finished
        finished = true;
        pointWriter.Dispose();
        BKDRadixSelector.PathSlice points = new BKDRadixSelector.PathSlice(pointWriter, 0, pointCount);
        // clean up pointers
        tempInput = null;
        pointWriter = null;
        int numLeaves = Math.ToIntExact((pointCount + config.MaxPointsInLeafNode() - 1) / config.MaxPointsInLeafNode());
        int numSplits = numLeaves - 1;
        CheckMaxLeafNodeCount(numLeaves);
        // NOTE: we could save the 1+ here, to use a bit less heap at search time, but then we'd need a
        // somewhat costly check at each
        // step of the recursion to recompute the split dim:
        // Indexed by nodeID, but first (root) nodeID is 1.  We do 1+ because the lead byte at each
        // recursion says which dim we split on.
        byte[] splitPackedValues = new byte[Math.MultiplyExact(numSplits, config.BytesPerDim())];
        byte[] splitDimensionValues = new byte[numSplits];
        // +1 because leaf count is power of 2 (e.g. 8), and innerNodeCount is power of 2 minus 1 (e.g.
        // 7)
        PackedLongValues.Builder leafBlockFPs = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        // Make sure the math above "worked":
        if (!(pointCount / numLeaves <= config.MaxPointsInLeafNode()))
            Debug.Fail("pointCount=" + pointCount + " numLeaves=" + numLeaves + " config.maxPointsInLeafNode()=" + config.MaxPointsInLeafNode());
        // We re-use the selector so we do not need to create an object every time.
        BKDRadixSelector radixSelector = new BKDRadixSelector(config, maxPointsSortInHeap, tempDir, tempFileNamePrefix);
        long dataStartFP = dataOut.GetFilePointer();
        try
        {
            int[] parentSplits = new int[config.NumIndexDims()];
            Build(0, numLeaves, points, dataOut, radixSelector, minPackedValue.Clone(), maxPackedValue.Clone(), parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, numLeaves, new int[config.MaxPointsInLeafNode()]);
            if (!(DummyArrays.Equals(parentSplits, new int[config.NumIndexDims()])))
                Debug.Fail("DummyArrays.Equals(parentSplits,newint[config.NumIndexDims()])");
            if (!(leafBlockFPs.Count() == numLeaves))
                Debug.Fail("leafBlockFPs.Count==numLeaves");
            // If no exception, we should have cleaned everything up:
            if (!(tempDir.GetCreatedFiles().IsEmpty()))
                Debug.Fail("tempDir.GetCreatedFiles().IsEmpty()"); // System.out.println("write time: " + ((System.nanoTime() - t1) / (double)
        //   TimeUnit.SECONDS.toNanos(1)) + " ms");
        }
        catch (Exception t)
        {
            IOUtils.DeleteFilesSuppressingExceptions(t, tempDir, tempDir.GetCreatedFiles());
            throw t;
        }

        Lucene.Util.LongValues leafBlockLongValues = leafBlockFPs.Build();
        scratchBytesRef1.bytes = splitPackedValues;
        scratchBytesRef1.length = config.BytesPerDim();
        return MakeWriter(metaOut, indexOut, splitDimensionValues, leafBlockLongValues, Math.ToIntExact(leafBlockFPs.Count), dataStartFP);
    }

    private IORunnable MakeWriter(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, byte[] splitDimensionValues, Lucene.Util.LongValues leafBlockFPs, int numLeaves, long dataStartFP)
    {
        BKDTreeLeafNodes leafNodes = new AnonymousBKDTreeLeafNodes1(this, leafBlockFPs, splitDimensionValues, numLeaves);
        return (() =>
        {
            // Write index:
            WriteIndex(metaOut, indexOut, config.MaxPointsInLeafNode(), leafNodes, dataStartFP);
        });
    }

    private sealed class AnonymousBKDTreeLeafNodes1 : BKDTreeLeafNodes
    {
        public long GetLeafLP(int index)
        {
            return leafBlockFPs[index];
        }

        public BytesRef GetSplitValue(int index)
        {
            this.pclass.scratchBytesRef1.offset = index * this.pclass.config.BytesPerDim();
            return this.pclass.scratchBytesRef1;
        }

        public int GetSplitDimension(int index)
        {
            return splitDimensionValues[index] & 0xff;
        }

        public int NumLeaves()
        {
            return numLeaves;
        }

        private readonly BKDWriter pclass;
        private readonly Lucene.Util.LongValues leafBlockFPs;
        private readonly byte[] splitDimensionValues;
        private readonly int numLeaves;
        public AnonymousBKDTreeLeafNodes1(BKDWriter pclass, Lucene.Util.LongValues leafBlockFPs, byte[] splitDimensionValues, int numLeaves)
        {
            this.pclass = pclass;
            this.leafBlockFPs = leafBlockFPs;
            this.splitDimensionValues = splitDimensionValues;
            this.numLeaves = numLeaves;
        }
    }

    /// <summary>
    /// Packs the two arrays, representing a semi-balanced binary tree, into a compact byte[]
    /// structure.
    /// </summary>
    private byte[] PackIndex(BKDTreeLeafNodes leafNodes)
    {
        /* Reused while packing the index */
        ByteBuffersDataOutput writeBuffer = ByteBuffersDataOutput.NewResettableInstance();
        // This is the "file" we append the byte[] to:
        IList<byte[]> blocks = new List();
        byte[] lastSplitValues = new byte[config.BytesPerDim() * config.NumIndexDims()];
        // System.out.println("\npack index");
        int totalSize = RecursePackIndex(writeBuffer, leafNodes, 0L, blocks, lastSplitValues, new bool[config.NumIndexDims()], false, 0, leafNodes.NumLeaves());
        // Compact the byte[] blocks into single byte index:
        byte[] index = new byte[totalSize];
        int upto = 0;
        foreach (byte[] block in blocks)
        {
            Array.Copy(block, 0, index, upto, block.Length);
            upto += block.Length;
        }

        if (!(upto == totalSize))
            Debug.Fail("upto==totalSize");
        return index;
    }

    /// <summary>
    /// Appends the current contents of writeBuffer as another block on the growing in-memory file
    /// </summary>
    private int AppendBlock(ByteBuffersDataOutput writeBuffer, IList<byte[]> blocks)
    {
        byte[] block = writeBuffer.ToArrayCopy();
        blocks.Add(block);
        writeBuffer.Reset();
        return block.Length;
    }

    /// <summary>
    /// lastSplitValues is per-dimension split value previously seen; we use this to prefix-code the
    /// split byte[] on each inner node
    /// </summary>
    private int RecursePackIndex(ByteBuffersDataOutput writeBuffer, BKDTreeLeafNodes leafNodes, long minBlockFP, IList<byte[]> blocks, byte[] lastSplitValues, bool[] negativeDeltas, bool isLeft, int leavesOffset, int numLeaves)
    {
        if (numLeaves == 1)
        {
            if (isLeft)
            {
                if (!(leafNodes.GetLeafLP(leavesOffset) - minBlockFP == 0))
                    Debug.Fail("leafNodes.GetLeafLP(leavesOffset)-minBlockFP==0");
                return 0;
            }
            else
            {
                long delta = leafNodes.GetLeafLP(leavesOffset) - minBlockFP;
                if (!(leafNodes.NumLeaves() == numLeaves || delta > 0))
                    Debug.Fail("expected delta > 0; got numLeaves =" + numLeaves + " and delta=" + delta);
                writeBuffer.WriteVLong(delta);
                return AppendBlock(writeBuffer, blocks);
            }
        }
        else
        {
            long leftBlockFP;
            if (isLeft)
            {
                // The left tree's left most leaf block FP is always the minimal FP:
                if (!(leafNodes.GetLeafLP(leavesOffset) == minBlockFP))
                    Debug.Fail("leafNodes.GetLeafLP(leavesOffset)==minBlockFP");
                leftBlockFP = minBlockFP;
            }
            else
            {
                leftBlockFP = leafNodes.GetLeafLP(leavesOffset);
                long delta = leftBlockFP - minBlockFP;
                if (!(leafNodes.NumLeaves() == numLeaves || delta > 0))
                    Debug.Fail("expected delta > 0; got numLeaves =" + numLeaves + " and delta=" + delta);
                writeBuffer.WriteVLong(delta);
            }

            int numLeftLeafNodes = GetNumLeftLeafNodes(numLeaves);
            int rightOffset = leavesOffset + numLeftLeafNodes;
            int splitOffset = rightOffset - 1;
            int splitDim = leafNodes.GetSplitDimension(splitOffset);
            BytesRef splitValue = leafNodes.GetSplitValue(splitOffset);
            int address = splitValue.offset;
            // System.out.println("recursePack inner nodeID=" + nodeID + " splitDim=" + splitDim + "
            // splitValue=" + new BytesRef(splitPackedValues, address, config.bytesPerDim()));
            // find common prefix with last split value in this dim:
            int prefix = commonPrefixComparator.Compare(splitValue.bytes, address, lastSplitValues, splitDim * config.BytesPerDim());
            int firstDiffByteDelta;
            if (prefix < config.BytesPerDim())
            {
                // System.out.println("  delta byte cur=" +
                // Integer.toHexString(splitPackedValues[address+prefix]&0xFF) + " prev=" +
                // Integer.toHexString(lastSplitValues[splitDim * config.bytesPerDim() + prefix]&0xFF) + "
                // negated?=" + negativeDeltas[splitDim]);
                firstDiffByteDelta = (splitValue.bytes[address + prefix] & 0xFF) - (lastSplitValues[splitDim * config.BytesPerDim() + prefix] & 0xFF);
                if (negativeDeltas[splitDim])
                {
                    firstDiffByteDelta = -firstDiffByteDelta;
                }

                // System.out.println("  delta=" + firstDiffByteDelta);
                if (!(firstDiffByteDelta > 0))
                    Debug.Fail("firstDiffByteDelta>0");
            }
            else
            {
                firstDiffByteDelta = 0;
            }

            // pack the prefix, splitDim and delta first diff byte into a single vInt:
            int code = (firstDiffByteDelta * (1 + config.BytesPerDim()) + prefix) * config.NumIndexDims() + splitDim;
            writeBuffer.WriteVInt(code);
            // write the split value, prefix coded vs. our parent's split value:
            int suffix = config.BytesPerDim() - prefix;
            byte[] savSplitValue = new byte[suffix];
            if (suffix > 1)
            {
                writeBuffer.WriteBytes(splitValue.bytes, address + prefix + 1, suffix - 1);
            }

            byte[] cmp = lastSplitValues.Clone();
            Array.Copy(lastSplitValues, splitDim * config.BytesPerDim() + prefix, savSplitValue, 0, suffix);
            // copy our split value into lastSplitValues for our children to prefix-code against
            Array.Copy(splitValue.bytes, address + prefix, lastSplitValues, splitDim * config.BytesPerDim() + prefix, suffix);
            int numBytes = AppendBlock(writeBuffer, blocks);
            // placeholder for left-tree numBytes; we need this so that at search time if we only need to
            // recurse into the right sub-tree we can
            // quickly seek to its starting point
            int idxSav = blocks.Count;
            blocks.Add(null);
            bool savNegativeDelta = negativeDeltas[splitDim];
            negativeDeltas[splitDim] = true;
            int leftNumBytes = RecursePackIndex(writeBuffer, leafNodes, leftBlockFP, blocks, lastSplitValues, negativeDeltas, true, leavesOffset, numLeftLeafNodes);
            if (numLeftLeafNodes != 1)
            {
                writeBuffer.WriteVInt(leftNumBytes);
            }
            else
            {
                if (!(leftNumBytes == 0))
                    Debug.Fail("leftNumBytes=" + leftNumBytes);
            }

            byte[] bytes2 = writeBuffer.ToArrayCopy();
            writeBuffer.Reset();
            // replace our placeholder:
            blocks[idxSav] = bytes2;
            negativeDeltas[splitDim] = false;
            int rightNumBytes = RecursePackIndex(writeBuffer, leafNodes, leftBlockFP, blocks, lastSplitValues, negativeDeltas, false, rightOffset, numLeaves - numLeftLeafNodes);
            negativeDeltas[splitDim] = savNegativeDelta;
            // restore lastSplitValues to what caller originally passed us:
            Array.Copy(savSplitValue, 0, lastSplitValues, splitDim * config.BytesPerDim() + prefix, suffix);
            if (!(DummyArrays.Equals(lastSplitValues, cmp)))
                Debug.Fail("DummyArrays.Equals(lastSplitValues,cmp)");
            return numBytes + bytes2.Length + leftNumBytes + rightNumBytes;
        }
    }

    private void WriteIndex(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, int countPerLeaf, BKDTreeLeafNodes leafNodes, long dataStartFP)
    {
        byte[] packedIndex = PackIndex(leafNodes);
        WriteIndex(metaOut, indexOut, countPerLeaf, leafNodes.NumLeaves(), packedIndex, dataStartFP);
    }

    private void WriteIndex(Lucene.Store.IndexOutput metaOut, Lucene.Store.IndexOutput indexOut, int countPerLeaf, int numLeaves, byte[] packedIndex, long dataStartFP)
    {
        CodecUtil.WriteHeader(metaOut, CODEC_NAME, version);
        metaOut.WriteVInt(config.NumDims());
        metaOut.WriteVInt(config.NumIndexDims());
        metaOut.WriteVInt(countPerLeaf);
        metaOut.WriteVInt(config.BytesPerDim());
        if (!(numLeaves > 0))
            Debug.Fail("numLeaves>0");
        metaOut.WriteVInt(numLeaves);
        metaOut.WriteBytes(minPackedValue, 0, config.PackedIndexBytesLength());
        metaOut.WriteBytes(maxPackedValue, 0, config.PackedIndexBytesLength());
        metaOut.WriteVLong(pointCount);
        metaOut.WriteVInt(docsSeen.Cardinality());
        metaOut.WriteVInt(packedIndex.Length);
        metaOut.WriteLong(dataStartFP);
        // If metaOut and indexOut are the same file, we account for the fact that
        // writing a long makes the index start 8 bytes later.
        metaOut.WriteLong(indexOut.GetFilePointer() + (metaOut == indexOut ? sizeof(long) : 0));
        indexOut.WriteBytes(packedIndex, 0, packedIndex.Length);
    }

    private void WriteLeafBlockDocs(Lucene.Store.DataOutput @out, int[] docIDs, int start, int count)
    {
        if (!(count > 0))
            Debug.Fail("config.maxPointsInLeafNode()=" + config.MaxPointsInLeafNode());
        @out.WriteVInt(count);
        docIdsWriter.WriteDocIds(docIDs, start, count, @out);
    }

    private void WriteLeafBlockPackedValues(Lucene.Store.DataOutput @out, int[] commonPrefixLengths, int count, int sortedDim, IntFunction<BytesRef> packedValues, int leafCardinality)
    {
        int prefixLenSum = DummyArrays.Stream(commonPrefixLengths).Sum();
        if (prefixLenSum == config.packedBytesLength)
        {
            // all values in this block are equal
            @out.WriteByte(unchecked((byte)(-1)));
        }
        else
        {
            if (!(commonPrefixLengths[sortedDim] < config.BytesPerDim()))
                Debug.Fail("commonPrefixLengths[sortedDim]<config.BytesPerDim()");
            // estimate if storing the values with cardinality is cheaper than storing all values.
            int compressedByteOffset = sortedDim * config.BytesPerDim() + commonPrefixLengths[sortedDim];
            int highCardinalityCost;
            int lowCardinalityCost;
            if (count == leafCardinality)
            {
                // all values in this block are different
                highCardinalityCost = 0;
                lowCardinalityCost = 1;
            }
            else
            {
                // compute cost of runLen compression
                int numRunLens = 0;
                for (int i = 0; i < count;)
                {
                    // do run-length compression on the byte at compressedByteOffset
                    int runLen = RunLen(packedValues, i, Math.Min(i + 0xff, count), compressedByteOffset);
                    if (!(runLen <= 0xff))
                        Debug.Fail("runLen<=0xff");
                    numRunLens++;
                    i += runLen;
                }

                // Add cost of runLen compression
                highCardinalityCost = count * (config.PackedBytesLength() - prefixLenSum - 1) + 2 * numRunLens;
                // +1 is the byte needed for storing the cardinality
                lowCardinalityCost = leafCardinality * (config.PackedBytesLength() - prefixLenSum + 1);
            }

            if (lowCardinalityCost <= highCardinalityCost)
            {
                @out.WriteByte(unchecked((byte)(-2)));
                WriteLowCardinalityLeafBlockPackedValues(@out, commonPrefixLengths, count, packedValues);
            }
            else
            {
                @out.WriteByte((byte)(sortedDim));
                WriteHighCardinalityLeafBlockPackedValues(@out, commonPrefixLengths, count, sortedDim, packedValues, compressedByteOffset);
            }
        }
    }

    private void WriteLowCardinalityLeafBlockPackedValues(Lucene.Store.DataOutput @out, int[] commonPrefixLengths, int count, IntFunction<BytesRef> packedValues)
    {
        if (config.NumIndexDims() != 1)
        {
            WriteActualBounds(@out, commonPrefixLengths, count, packedValues);
        }

        BytesRef value = packedValues.Apply(0);
        Array.Copy(value.bytes, value.offset, scratch, 0, config.PackedBytesLength());
        int cardinality = 1;
        for (int i = 1; i < count; i++)
        {
            value = packedValues.Apply(i);
            for (int dim = 0; dim < config.NumDims(); dim++)
            {
                int start = dim * config.BytesPerDim();
                if (equalsPredicate.Test(value.bytes, value.offset + start, scratch, start) == false)
                {
                    @out.WriteVInt(cardinality);
                    for (int j = 0; j < config.NumDims(); j++)
                    {
                        @out.WriteBytes(scratch, j * config.BytesPerDim() + commonPrefixLengths[j], config.BytesPerDim() - commonPrefixLengths[j]);
                    }

                    Array.Copy(value.bytes, value.offset, scratch, 0, config.PackedBytesLength());
                    cardinality = 1;
                    break;
                }
                else if (dim == config.NumDims() - 1)
                {
                    cardinality++;
                }
            }
        }

        @out.WriteVInt(cardinality);
        for (int i = 0; i < config.NumDims(); i++)
        {
            @out.WriteBytes(scratch, i * config.BytesPerDim() + commonPrefixLengths[i], config.BytesPerDim() - commonPrefixLengths[i]);
        }
    }

    private void WriteHighCardinalityLeafBlockPackedValues(Lucene.Store.DataOutput @out, int[] commonPrefixLengths, int count, int sortedDim, IntFunction<BytesRef> packedValues, int compressedByteOffset)
    {
        if (config.NumIndexDims() != 1)
        {
            WriteActualBounds(@out, commonPrefixLengths, count, packedValues);
        }

        commonPrefixLengths[sortedDim]++;
        for (int i = 0; i < count;)
        {
            // do run-length compression on the byte at compressedByteOffset
            int runLen = RunLen(packedValues, i, Math.Min(i + 0xff, count), compressedByteOffset);
            if (!(runLen <= 0xff))
                Debug.Fail("runLen<=0xff");
            BytesRef first = packedValues.Apply(i);
            byte prefixByte = first.bytes[first.offset + compressedByteOffset];
            @out.WriteByte(prefixByte);
            @out.WriteByte((byte)(runLen));
            WriteLeafBlockPackedValuesRange(@out, commonPrefixLengths, i, i + runLen, packedValues);
            i += runLen;
            if (!(i <= count))
                Debug.Fail("i<=count");
        }
    }

    private void WriteActualBounds(Lucene.Store.DataOutput @out, int[] commonPrefixLengths, int count, IntFunction<BytesRef> packedValues)
    {
        for (int dim = 0; dim < config.NumIndexDims(); ++dim)
        {
            int commonPrefixLength = commonPrefixLengths[dim];
            int suffixLength = config.BytesPerDim() - commonPrefixLength;
            if (suffixLength > 0)
            {
                BytesRef[] minMax = ComputeMinMax(count, packedValues, dim * config.BytesPerDim() + commonPrefixLength, suffixLength);
                BytesRef min = minMax[0];
                BytesRef max = minMax[1];
                @out.WriteBytes(min.bytes, min.offset, min.length);
                @out.WriteBytes(max.bytes, max.offset, max.length);
            }
        }
    }

    /// <summary>
    /// Return an array that contains the min and max values for the [offset, offset+length] interval
    /// of the given {@link BytesRef}s.
    /// </summary>
    private static BytesRef[] ComputeMinMax(int count, IntFunction<BytesRef> packedValues, int offset, int length)
    {
        if (!(length > 0))
            Debug.Fail("length>0");
        BytesRefBuilder min = new BytesRefBuilder();
        BytesRefBuilder max = new BytesRefBuilder();
        BytesRef first = packedValues.Apply(0);
        min.CopyBytes(first.bytes, first.offset + offset, length);
        max.CopyBytes(first.bytes, first.offset + offset, length);
        for (int i = 1; i < count; ++i)
        {
            BytesRef candidate = packedValues.Apply(i);
            if (DummyArrays.CompareUnsigned(min.Bytes(), 0, length, candidate.bytes, candidate.offset + offset, candidate.offset + offset + length) > 0)
            {
                min.CopyBytes(candidate.bytes, candidate.offset + offset, length);
            }
            else if (DummyArrays.CompareUnsigned(max.Bytes(), 0, length, candidate.bytes, candidate.offset + offset, candidate.offset + offset + length) < 0)
            {
                max.CopyBytes(candidate.bytes, candidate.offset + offset, length);
            }
        }

        return new BytesRef[]
        {
            min.Get(),
            max.Get()
        };
    }

    private void WriteLeafBlockPackedValuesRange(Lucene.Store.DataOutput @out, int[] commonPrefixLengths, int start, int end, IntFunction<BytesRef> packedValues)
    {
        for (int i = start; i < end; ++i)
        {
            BytesRef @ref = packedValues.Apply(i);
            if (!(@ref.length == config.PackedBytesLength()))
                Debug.Fail("@ref.length==config.PackedBytesLength()");
            for (int dim = 0; dim < config.NumDims(); dim++)
            {
                int prefix = commonPrefixLengths[dim];
                @out.WriteBytes(@ref.bytes, @ref.offset + dim * config.BytesPerDim() + prefix, config.BytesPerDim() - prefix);
            }
        }
    }

    private static int RunLen(IntFunction<BytesRef> packedValues, int start, int end, int byteOffset)
    {
        BytesRef first = packedValues.Apply(start);
        byte b = first.bytes[first.offset + byteOffset];
        for (int i = start + 1; i < end; ++i)
        {
            BytesRef @ref = packedValues.Apply(i);
            byte b2 = @ref.bytes[@ref.offset + byteOffset];
            if (!((uint)(b2) >= (uint)(b)))
                Debug.Fail("(uint)(b2)>=(uint)(b)");
            if (b != b2)
            {
                return i - start;
            }
        }

        return end - start;
    }

    private void WriteCommonPrefixes(Lucene.Store.DataOutput @out, int[] commonPrefixes, byte[] packedValue)
    {
        for (int dim = 0; dim < config.NumDims(); dim++)
        {
            @out.WriteVInt(commonPrefixes[dim]);
            // System.out.println(commonPrefixes[dim] + " of " + config.bytesPerDim());
            @out.WriteBytes(packedValue, dim * config.BytesPerDim(), commonPrefixes[dim]);
        }
    }

    public virtual void Dispose()
    {
        finished = true;
        if (tempInput != null)
        {
            // NOTE: this should only happen on exception, e.g. caller calls close w/o calling finish:
            try
            {
                tempInput.Dispose();
            }
            finally
            {
                tempDir.DeleteFile(tempInput.GetName());
                tempInput = null;
            }
        }
    }

    /// <summary>
    /// Called on exception, to check whether the checksum is also corrupt in this source, and add that
    /// information (checksum matched or didn't) as a suppressed exception.
    /// </summary>
    private Exception VerifyChecksum(Exception priorException, PointWriter writer)
    {
        if (!(priorException != null))
            Debug.Fail("priorException!=null");
        // TODO: we could improve this, to always validate checksum as we recurse, if we shared left and
        // right reader after recursing to children, and possibly within recursed children,
        // since all together they make a single pass through the file.  But this is a sizable re-org,
        // and would mean leaving readers (IndexInputs) open for longer:
        if (writer is OfflinePointWriter opw)
        {
            // We are reading from a temp file; go verify the checksum:
            string tempFileName = opw.name;
            if (tempDir.GetCreatedFiles().Contains(tempFileName))
            {
                using (Lucene.Store.ChecksumIndexInput @in = tempDir.OpenChecksumInput(tempFileName))
                {
                    CodecUtil.CheckFooter(@in, priorException);
                }
            }
        }

        // We are reading from heap; nothing to add:
        throw IOUtils.RethrowAlways(priorException);
    }

    /// <summary>
    /// Pick the next dimension to split.
    /// </summary>
    /// <param name = "minPackedValue">the min values for all dimensions</param>
    /// <param name = "maxPackedValue">the max values for all dimensions</param>
    /// <param name = "parentSplits">how many times each dim has been split on the parent levels</param>
    /// <returns>the dimension to split</returns>
    protected virtual int Split(byte[] minPackedValue, byte[] maxPackedValue, int[] parentSplits)
    {
        // First look at whether there is a dimension that has split less than 2x less than
        // the dim that has most splits, and return it if there is such a dimension and it
        // does not only have equals values. This helps ensure all dimensions are indexed.
        int maxNumSplits = 0;
        foreach (int numSplits in parentSplits)
        {
            maxNumSplits = Math.Max(maxNumSplits, numSplits);
        }

        for (int dim = 0; dim < config.NumIndexDims(); ++dim)
        {
            int offset = dim * config.BytesPerDim();
            if (parentSplits[dim] < maxNumSplits / 2 && comparator.Compare(minPackedValue, offset, maxPackedValue, offset) != 0)
            {
                return dim;
            }
        }

        // Find which dim has the largest span so we can split on it:
        int splitDim = -1;
        for (int dim = 0; dim < config.NumIndexDims(); dim++)
        {
            NumericUtils.Subtract(config.BytesPerDim(), dim, maxPackedValue, minPackedValue, scratchDiff);
            if (splitDim == -1 || comparator.Compare(scratchDiff, 0, scratch, 0) > 0)
            {
                Array.Copy(scratchDiff, 0, scratch, 0, config.BytesPerDim());
                splitDim = dim;
            }
        }

        // System.out.println("SPLIT: " + splitDim);
        return splitDim;
    }

    /// <summary>
    /// Pull a partition back into heap once the point count is low enough while recursing.
    /// </summary>
    private HeapPointWriter SwitchToHeap(PointWriter source)
    {
        int count = checked((int)source.Count());
        try
        {
            using (PointReader reader = source.GetReader(0, source.Count()))
            using (HeapPointWriter writer = new HeapPointWriter(config, count))
            {
                for (int i = 0; i < count; i++)
                {
                    bool hasNext = reader.Next();
                    if (!(hasNext))
                        Debug.Fail("hasNext");
                    writer.Append(reader.PointValue());
                }

                source.Destroy();
                return writer;
            }
        }
        catch (Exception t)
        {
            throw VerifyChecksum(t, source);
        }
    }

    /* Recursively reorders the provided reader and writes the bkd-tree on the fly; this method is used
     * when we are writing a new segment directly from IndexWriter's indexing buffer (MutablePointsReader). */
    private void Build(int leavesOffset, int numLeaves, MutablePointTree reader, int from, int to, Lucene.Store.IndexOutput @out, byte[] minPackedValue, byte[] maxPackedValue, int[] parentSplits, byte[] splitPackedValues, byte[] splitDimensionValues, long[] leafBlockFPs, int[] spareDocIds)
    {
        if (numLeaves == 1)
        {
            // leaf node
            int count = to - from;
            if (!(count <= config.MaxPointsInLeafNode()))
                Debug.Fail("count<=config.MaxPointsInLeafNode()");
            // Compute common prefixes
            DummyArrays.Fill(commonPrefixLengths, config.bytesPerDim);
            reader.GetValue(from, scratchBytesRef1);
            for (int i = from + 1; i < to; ++i)
            {
                reader.GetValue(i, scratchBytesRef2);
                for (int dim = 0; dim < config.NumDims(); dim++)
                {
                    int offset = dim * config.BytesPerDim();
                    int dimensionPrefixLength = commonPrefixLengths[dim];
                    commonPrefixLengths[dim] = Math.Min(dimensionPrefixLength, commonPrefixComparator.Compare(scratchBytesRef1.bytes, scratchBytesRef1.offset + offset, scratchBytesRef2.bytes, scratchBytesRef2.offset + offset));
                }
            }

            // Find the dimension that has the least number of unique bytes at commonPrefixLengths[dim]
            FixedBitSet[] usedBytes = new FixedBitSet[config.NumDims()];
            for (int dim = 0; dim < config.NumDims(); ++dim)
            {
                if (commonPrefixLengths[dim] < config.BytesPerDim())
                {
                    usedBytes[dim] = new FixedBitSet(256);
                }
            }

            for (int i = from + 1; i < to; ++i)
            {
                for (int dim = 0; dim < config.NumDims(); dim++)
                {
                    if (usedBytes[dim] != null)
                    {
                        byte b = reader.GetByteAt(i, dim * config.bytesPerDim + commonPrefixLengths[dim]);
                        usedBytes[dim].Set((int)(uint)(b));
                    }
                }
            }

            int sortedDim = 0;
            int sortedDimCardinality = int.MaxValue;
            for (int dim = 0; dim < config.NumDims(); ++dim)
            {
                if (usedBytes[dim] != null)
                {
                    int cardinality = usedBytes[dim].Cardinality();
                    if (cardinality < sortedDimCardinality)
                    {
                        sortedDim = dim;
                        sortedDimCardinality = cardinality;
                    }
                }
            }

            // sort by sortedDim
            MutablePointTreeReaderUtils.SortByDim(config, sortedDim, commonPrefixLengths, reader, from, to, scratchBytesRef1, scratchBytesRef2);
            BytesRef comparator = scratchBytesRef1;
            BytesRef collector = scratchBytesRef2;
            reader.GetValue(from, comparator);
            int leafCardinality = 1;
            for (int i = from + 1; i < to; ++i)
            {
                reader.GetValue(i, collector);
                for (int dim = 0; dim < config.NumDims(); dim++)
                {
                    int start = dim * config.BytesPerDim();
                    if (equalsPredicate.Test(collector.bytes, collector.offset + start, comparator.bytes, comparator.offset + start) == false)
                    {
                        leafCardinality++;
                        BytesRef scratch = collector;
                        collector = comparator;
                        comparator = scratch;
                        break;
                    }
                }
            }

            // Save the block file pointer:
            leafBlockFPs[leavesOffset] = @out.GetFilePointer();
            // Write doc IDs
            int[] docIDs = spareDocIds;
            for (int i = from; i < to; ++i)
            {
                docIDs[i - from] = reader.GetDocID(i);
            }

            // System.out.println("writeLeafBlock pos=" + out.getFilePointer());
            WriteLeafBlockDocs(@out, docIDs, 0, count);
            // Write the common prefixes:
            reader.GetValue(from, scratchBytesRef1);
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset, scratch, 0, config.PackedBytesLength());
            WriteCommonPrefixes(@out, commonPrefixLengths, scratch);
            // Write the full values:
            IntFunction<BytesRef> packedValues = ((i) =>
            {
                reader.GetValue(from + i, scratchBytesRef1);
                return scratchBytesRef1;
            });
            if (!(ValuesInOrderAndBounds(config, count, sortedDim, minPackedValue, maxPackedValue, packedValues, docIDs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(config,count,sortedDim,minPackedValue,maxPackedValue,packedValues,docIDs,0)");
            WriteLeafBlockPackedValues(@out, commonPrefixLengths, count, sortedDim, packedValues, leafCardinality);
        }
        else
        {
            int splitDim;
            // compute the split dimension and partition around it
            if (config.NumIndexDims() == 1)
            {
                splitDim = 0;
            }
            else
            {
                // for dimensions > 2 we recompute the bounds for the current inner node to help the
                // algorithm choose best
                // split dimensions. Because it is an expensive operation, the frequency we recompute the
                // bounds is given
                // by SPLITS_BEFORE_EXACT_BOUNDS.
                if (numLeaves != leafBlockFPs.Length && config.NumIndexDims() > 2 && DummyArrays.Stream(parentSplits).Sum() % SPLITS_BEFORE_EXACT_BOUNDS == 0)
                {
                    ComputePackedValueBounds(reader, from, to, minPackedValue, maxPackedValue, scratchBytesRef1);
                }

                splitDim = Split(minPackedValue, maxPackedValue, parentSplits);
            }

            // How many leaves will be in the left tree:
            int numLeftLeafNodes = GetNumLeftLeafNodes(numLeaves);
            // How many points will be in the left tree:
            int mid = from + numLeftLeafNodes * config.MaxPointsInLeafNode();
            int commonPrefixLen = commonPrefixComparator.Compare(minPackedValue, splitDim * config.BytesPerDim(), maxPackedValue, splitDim * config.BytesPerDim());
            MutablePointTreeReaderUtils.Partition(config, maxDoc, splitDim, commonPrefixLen, reader, from, to, mid, scratchBytesRef1, scratchBytesRef2);
            int rightOffset = leavesOffset + numLeftLeafNodes;
            int splitOffset = rightOffset - 1;
            // set the split value
            int address = splitOffset * config.BytesPerDim();
            splitDimensionValues[splitOffset] = (byte)(splitDim);
            reader.GetValue(mid, scratchBytesRef1);
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), splitPackedValues, address, config.BytesPerDim());
            byte[] minSplitPackedValue = ArrayUtil.CopyOfSubArray(minPackedValue, 0, config.PackedIndexBytesLength());
            byte[] maxSplitPackedValue = ArrayUtil.CopyOfSubArray(maxPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), minSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), maxSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            // recurse
            parentSplits[splitDim]++;
            Build(leavesOffset, numLeftLeafNodes, reader, from, mid, @out, minPackedValue, maxSplitPackedValue, parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, spareDocIds);
            Build(rightOffset, numLeaves - numLeftLeafNodes, reader, mid, to, @out, minSplitPackedValue, maxPackedValue, parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, spareDocIds);
            parentSplits[splitDim]--;
        }
    }

    private void ComputePackedValueBounds(BKDRadixSelector.PathSlice slice, byte[] minPackedValue, byte[] maxPackedValue)
    {
        using (PointReader reader = slice.Writer().GetReader(slice.Start(), slice.Count()))
        {
            if (reader.Next() == false)
            {
                return;
            }

            BytesRef value = reader.PointValue().PackedValue();
            Array.Copy(value.bytes, value.offset, minPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(value.bytes, value.offset, maxPackedValue, 0, config.PackedIndexBytesLength());
            while (reader.Next())
            {
                value = reader.PointValue().PackedValue();
                for (int dim = 0; dim < config.NumIndexDims(); dim++)
                {
                    int startOffset = dim * config.BytesPerDim();
                    if (comparator.Compare(value.bytes, value.offset + startOffset, minPackedValue, startOffset) < 0)
                    {
                        Array.Copy(value.bytes, value.offset + startOffset, minPackedValue, startOffset, config.BytesPerDim());
                    }
                    else if (comparator.Compare(value.bytes, value.offset + startOffset, maxPackedValue, startOffset) > 0)
                    {
                        Array.Copy(value.bytes, value.offset + startOffset, maxPackedValue, startOffset, config.BytesPerDim());
                    }
                }
            }
        }
    }

    /// <summary>
    /// The point writer contains the data that is going to be split using radix selection. /* This
    /// method is used when we are merging previously written segments, in the numDims > 1 case.
    /// </summary>
    private void Build(int leavesOffset, int numLeaves, BKDRadixSelector.PathSlice points, Lucene.Store.IndexOutput @out, BKDRadixSelector radixSelector, byte[] minPackedValue, byte[] maxPackedValue, int[] parentSplits, byte[] splitPackedValues, byte[] splitDimensionValues, PackedLongValues.Builder leafBlockFPs, int totalNumLeaves, int[] spareDocIds)
    {
        if (numLeaves == 1)
        {
            // Leaf node: write block
            // We can write the block in any order so by default we write it sorted by the dimension that
            // has the
            // least number of unique bytes at commonPrefixLengths[dim], which makes compression more
            // efficient
            HeapPointWriter heapSource;
            if (points.Writer() is HeapPointWriter == false)
            {
                // Adversarial cases can cause this, e.g. merging big segments with most of the points
                // deleted
                heapSource = SwitchToHeap(points.Writer());
            }
            else
            {
                heapSource = (HeapPointWriter)(points.Writer());
            }

            int from = Math.ToIntExact(points.Start());
            int to = Math.ToIntExact(points.Start() + points.Count());
            // we store common prefix on scratch
            ComputeCommonPrefixLength(heapSource, scratch, from, to);
            int sortedDim = 0;
            int sortedDimCardinality = int.MaxValue;
            FixedBitSet[] usedBytes = new FixedBitSet[config.NumDims()];
            for (int dim = 0; dim < config.NumDims(); ++dim)
            {
                if (commonPrefixLengths[dim] < config.BytesPerDim())
                {
                    usedBytes[dim] = new FixedBitSet(256);
                }
            }

            // Find the dimension to compress
            for (int dim = 0; dim < config.NumDims(); dim++)
            {
                int prefix = commonPrefixLengths[dim];
                if (prefix < config.BytesPerDim())
                {
                    int offset = dim * config.BytesPerDim();
                    for (int i = from; i < to; ++i)
                    {
                        PointValue value = heapSource.GetPackedValueSlice(i);
                        BytesRef packedValue = value.PackedValue();
                        int bucket = packedValue.bytes[packedValue.offset + offset + prefix] & 0xff;
                        usedBytes[dim].Set(bucket);
                    }

                    int cardinality = usedBytes[dim].Cardinality();
                    if (cardinality < sortedDimCardinality)
                    {
                        sortedDim = dim;
                        sortedDimCardinality = cardinality;
                    }
                }
            }

            // sort the chosen dimension
            radixSelector.HeapRadixSort(heapSource, from, to, sortedDim, commonPrefixLengths[sortedDim]);
            // compute cardinality
            int leafCardinality = heapSource.ComputeCardinality(from, to, commonPrefixLengths);
            // Save the block file pointer:
            leafBlockFPs.Add(@out.GetFilePointer());
            // System.out.println("  write leaf block @ fp=" + out.getFilePointer());
            // Write docIDs first, as their own chunk, so that at intersect time we can add all docIDs w/o
            // loading the values:
            int count = to - from;
            if (!(count > 0))
                Debug.Fail("numLeaves=" + numLeaves + " leavesOffset=" + leavesOffset);
            if (!(count <= spareDocIds.Length))
                Debug.Fail("count=" + count + " > length=" + spareDocIds.Length);
            // Write doc IDs
            int[] docIDs = spareDocIds;
            for (int i = 0; i < count; i++)
            {
                docIDs[i] = heapSource.GetPackedValueSlice(from + i).DocID();
            }

            WriteLeafBlockDocs(@out, docIDs, 0, count);
            // TODO: minor opto: we don't really have to write the actual common prefixes, because
            // BKDReader on recursing can regenerate it for us
            // from the index, much like how terms dict does so from the FST:
            // Write the common prefixes:
            WriteCommonPrefixes(@out, commonPrefixLengths, scratch);
            // Write the full values:
            IntFunction<BytesRef> packedValues = ((i) => heapSource.GetPackedValueSlice(from + i).PackedValue());
            if (!(ValuesInOrderAndBounds(config, count, sortedDim, minPackedValue, maxPackedValue, packedValues, docIDs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(config,count,sortedDim,minPackedValue,maxPackedValue,packedValues,docIDs,0)");
            WriteLeafBlockPackedValues(@out, commonPrefixLengths, count, sortedDim, packedValues, leafCardinality);
        }
        else
        {
            int splitDim;
            if (config.NumIndexDims() == 1)
            {
                splitDim = 0;
            }
            else
            {
                // for dimensions > 2 we recompute the bounds for the current inner node to help the
                // algorithm choose best
                // split dimensions. Because it is an expensive operation, the frequency we recompute the
                // bounds is given
                // by SPLITS_BEFORE_EXACT_BOUNDS.
                if (numLeaves != totalNumLeaves && config.NumIndexDims() > 2 && DummyArrays.Stream(parentSplits).Sum() % SPLITS_BEFORE_EXACT_BOUNDS == 0)
                {
                    ComputePackedValueBounds(points, minPackedValue, maxPackedValue);
                }

                splitDim = Split(minPackedValue, maxPackedValue, parentSplits);
            }

            if (!(numLeaves <= totalNumLeaves))
                Debug.Fail("numLeaves=" + numLeaves + " totalNumLeaves=" + totalNumLeaves);
            // How many leaves will be in the left tree:
            int numLeftLeafNodes = GetNumLeftLeafNodes(numLeaves);
            // How many points will be in the left tree:
            long leftCount = numLeftLeafNodes * (long)(config.MaxPointsInLeafNode());
            BKDRadixSelector.PathSlice[] slices = new BKDRadixSelector.PathSlice[2];
            int commonPrefixLen = commonPrefixComparator.Compare(minPackedValue, splitDim * config.BytesPerDim(), maxPackedValue, splitDim * config.BytesPerDim());
            byte[] splitValue = radixSelector.Select(points, slices, points.Start(), points.Start() + points.Count(), points.Start() + leftCount, splitDim, commonPrefixLen);
            int rightOffset = leavesOffset + numLeftLeafNodes;
            int splitValueOffset = rightOffset - 1;
            splitDimensionValues[splitValueOffset] = (byte)(splitDim);
            int address = splitValueOffset * config.BytesPerDim();
            Array.Copy(splitValue, 0, splitPackedValues, address, config.BytesPerDim());
            byte[] minSplitPackedValue = new byte[config.PackedIndexBytesLength()];
            Array.Copy(minPackedValue, 0, minSplitPackedValue, 0, config.PackedIndexBytesLength());
            byte[] maxSplitPackedValue = new byte[config.PackedIndexBytesLength()];
            Array.Copy(maxPackedValue, 0, maxSplitPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(splitValue, 0, minSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            Array.Copy(splitValue, 0, maxSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            parentSplits[splitDim]++;
            // Recurse on left tree:
            Build(leavesOffset, numLeftLeafNodes, slices[0], @out, radixSelector, minPackedValue, maxSplitPackedValue, parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, totalNumLeaves, spareDocIds);
            // Recurse on right tree:
            Build(rightOffset, numLeaves - numLeftLeafNodes, slices[1], @out, radixSelector, minSplitPackedValue, maxPackedValue, parentSplits, splitPackedValues, splitDimensionValues, leafBlockFPs, totalNumLeaves, spareDocIds);
            parentSplits[splitDim]--;
        }
    }

    private void ComputeCommonPrefixLength(HeapPointWriter heapPointWriter, byte[] commonPrefix, int from, int to)
    {
        DummyArrays.Fill(commonPrefixLengths, config.BytesPerDim());
        PointValue value = heapPointWriter.GetPackedValueSlice(from);
        BytesRef packedValue = value.PackedValue();
        for (int dim = 0; dim < config.NumDims(); dim++)
        {
            Array.Copy(packedValue.bytes, packedValue.offset + dim * config.BytesPerDim(), commonPrefix, dim * config.BytesPerDim(), config.BytesPerDim());
        }

        for (int i = from + 1; i < to; i++)
        {
            value = heapPointWriter.GetPackedValueSlice(i);
            packedValue = value.PackedValue();
            for (int dim = 0; dim < config.NumDims(); dim++)
            {
                if (commonPrefixLengths[dim] != 0)
                {
                    commonPrefixLengths[dim] = Math.Min(commonPrefixLengths[dim], commonPrefixComparator.Compare(commonPrefix, dim * config.BytesPerDim(), packedValue.bytes, packedValue.offset + dim * config.BytesPerDim()));
                }
            }
        }
    }

    // only called from assert
    private static bool ValuesInOrderAndBounds(BKDConfig config, int count, int sortedDim, byte[] minPackedValue, byte[] maxPackedValue, IntFunction<BytesRef> values, int[] docs, int docsOffset)
    {
        byte[] lastPackedValue = new byte[config.PackedBytesLength()];
        int lastDoc = -1;
        for (int i = 0; i < count; i++)
        {
            BytesRef packedValue = values.Apply(i);
            if (!(packedValue.length == config.PackedBytesLength()))
                Debug.Fail("packedValue.length==config.PackedBytesLength()");
            if (!(ValueInOrder(config, i, sortedDim, lastPackedValue, packedValue.bytes, packedValue.offset, docs[docsOffset + i], lastDoc)))
                Debug.Fail("ValueInOrder(config,i,sortedDim,lastPackedValue,packedValue.bytes,packedValue.offset,docs[docsOffset+i],lastDoc)");
            lastDoc = docs[docsOffset + i];
            // Make sure this value does in fact fall within this leaf cell:
            if (!(ValueInBounds(config, packedValue, minPackedValue, maxPackedValue)))
                Debug.Fail("ValueInBounds(config,packedValue,minPackedValue,maxPackedValue)");
        }

        return true;
    }

    // only called from assert
    private static bool ValueInOrder(BKDConfig config, long ord, int sortedDim, byte[] lastPackedValue, byte[] packedValue, int packedValueOffset, int doc, int lastDoc)
    {
        int dimOffset = sortedDim * config.BytesPerDim();
        if (ord > 0)
        {
            int cmp = DummyArrays.CompareUnsigned(lastPackedValue, dimOffset, dimOffset + config.BytesPerDim(), packedValue, packedValueOffset + dimOffset, packedValueOffset + dimOffset + config.BytesPerDim());
            if (cmp > 0)
            {
                throw new InvalidOperationException("values out of order: last value=" + new BytesRef(lastPackedValue) + " current value=" + new BytesRef(packedValue, packedValueOffset, config.PackedBytesLength()) + " ord=" + ord);
            }

            if (cmp == 0 && config.NumDims() > config.NumIndexDims())
            {
                cmp = DummyArrays.CompareUnsigned(lastPackedValue, config.PackedIndexBytesLength(), config.PackedBytesLength(), packedValue, packedValueOffset + config.PackedIndexBytesLength(), packedValueOffset + config.PackedBytesLength());
                if (cmp > 0)
                {
                    throw new InvalidOperationException("data values out of order: last value=" + new BytesRef(lastPackedValue) + " current value=" + new BytesRef(packedValue, packedValueOffset, config.PackedBytesLength()) + " ord=" + ord);
                }
            }

            if (cmp == 0 && doc < lastDoc)
            {
                throw new InvalidOperationException("docs out of order: last doc=" + lastDoc + " current doc=" + doc + " ord=" + ord);
            }
        }

        Array.Copy(packedValue, packedValueOffset, lastPackedValue, 0, config.PackedBytesLength());
        return true;
    }

    // only called from assert
    private static bool ValueInBounds(BKDConfig config, BytesRef packedValue, byte[] minPackedValue, byte[] maxPackedValue)
    {
        for (int dim = 0; dim < config.NumIndexDims(); dim++)
        {
            int offset = config.BytesPerDim() * dim;
            if (DummyArrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), minPackedValue, offset, offset + config.BytesPerDim()) < 0)
            {
                return false;
            }

            if (DummyArrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), maxPackedValue, offset, offset + config.BytesPerDim()) > 0)
            {
                return false;
            }
        }

        return true;
    }
}

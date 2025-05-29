using static Org.Apache.Lucene.Codecs.Simpletext.SimpleTextPointsWriter;
using Org.Apache.Lucene.Codecs;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Bkd;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
internal sealed class SimpleTextBKDWriter : IDisposable
{
    public static readonly string CODEC_NAME = "BKD";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_COMPRESSED_DOC_IDS = 1;
    public static readonly int VERSION_COMPRESSED_VALUES = 2;
    public static readonly int VERSION_IMPLICIT_SPLIT_DIM_1D = 3;
    public static readonly int VERSION_CURRENT = VERSION_IMPLICIT_SPLIT_DIM_1D;
    /// <summary>
    /// Default maximum heap to use, before spilling to (slower) disk
    /// </summary>
    public static readonly float DEFAULT_MAX_MB_SORT_IN_HEAP = 16.0F;
    /// <summary>
    /// How many dimensions we are storing at the leaf (data) nodes
    /// </summary>
    protected readonly BKDConfig config;
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal readonly TrackingDirectoryWrapper tempDir;
    internal readonly string tempFileNamePrefix;
    internal readonly double maxMBSortInHeap;
    internal readonly byte[] scratchDiff;
    internal readonly byte[] scratch1;
    internal readonly byte[] scratch2;
    internal readonly BytesRef scratchBytesRef1 = new BytesRef();
    internal readonly BytesRef scratchBytesRef2 = new BytesRef();
    internal readonly int[] commonPrefixLengths;
    protected readonly FixedBitSet docsSeen;
    private PointWriter pointWriter;
    private bool finished;
    private Org.Apache.Lucene.Store.IndexOutput tempInput;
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
    public SimpleTextBKDWriter(int maxDoc, Org.Apache.Lucene.Store.Directory tempDir, string tempFileNamePrefix, BKDConfig config, double maxMBSortInHeap, long totalPointCount)
    {
        VerifyParams(maxMBSortInHeap, totalPointCount);
        this.config = config;
        // We use tracking dir to deal with removing files on exception, so each place that
        // creates temp files doesn't need crazy try/finally/sucess logic:
        this.tempDir = new TrackingDirectoryWrapper(tempDir);
        this.tempFileNamePrefix = tempFileNamePrefix;
        this.totalPointCount = totalPointCount;
        this.maxDoc = maxDoc;
        docsSeen = new FixedBitSet(maxDoc);
        scratchDiff = new byte[config.BytesPerDim()];
        scratch1 = new byte[config.PackedBytesLength()];
        scratch2 = new byte[config.PackedBytesLength()];
        commonPrefixLengths = new int[config.NumDims()];
        minPackedValue = new byte[config.PackedIndexBytesLength()];
        maxPackedValue = new byte[config.PackedIndexBytesLength()];
        // Maximum number of points we hold in memory at any time
        maxPointsSortInHeap = (int)(((maxMBSortInHeap * 1024 * 1024) / (config.BytesPerDoc() * config.NumDims())));
        // Finally, we must be able to hold at least the leaf node in heap during build:
        if (maxPointsSortInHeap < config.MaxPointsInLeafNode())
        {
            throw new ArgumentException("maxMBSortInHeap=" + maxMBSortInHeap + " only allows for maxPointsSortInHeap=" + maxPointsSortInHeap + ", but this is less than config.maxPointsInLeafNode()=" + config.MaxPointsInLeafNode() + "; either increase maxMBSortInHeap or decrease config.maxPointsInLeafNode()");
        }

        this.maxMBSortInHeap = maxMBSortInHeap;
    }

    public static void VerifyParams(double maxMBSortInHeap, long totalPointCount)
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

    public void Add(byte[] packedValue, int docID)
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
            if (!(pointWriter == null))
                Debug.Fail("Point writer is already initialized");
            // total point count is an estimation but the final point count must be equal or lower to that
            // number.
            if (totalPointCount > maxPointsSortInHeap)
            {
                pointWriter = new OfflinePointWriter(config, tempDir, tempFileNamePrefix, "spill", 0);
                tempInput = ((OfflinePointWriter)(pointWriter)).@out;
            }
            else
            {
                pointWriter = new HeapPointWriter(config, Math.ToIntExact(totalPointCount));
            }

            Array.Copy(packedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(packedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength());
        }
        else
        {
            for (int dim = 0; dim < config.NumIndexDims(); dim++)
            {
                int offset = dim * config.BytesPerDim();
                if (Arrays.CompareUnsigned(packedValue, offset, offset + config.BytesPerDim(), minPackedValue, offset, offset + config.BytesPerDim()) < 0)
                {
                    Array.Copy(packedValue, offset, minPackedValue, offset, config.BytesPerDim());
                }

                if (Arrays.CompareUnsigned(packedValue, offset, offset + config.BytesPerDim(), maxPackedValue, offset, offset + config.BytesPerDim()) > 0)
                {
                    Array.Copy(packedValue, offset, maxPackedValue, offset, config.BytesPerDim());
                }
            }
        }

        pointWriter.Append(packedValue, docID);
        pointCount++;
        docsSeen.Set(docID);
    }

    /// <summary>
    /// How many points have been added so far
    /// </summary>
    public long GetPointCount()
    {
        return pointCount;
    }

    /// <summary>
    /// Write a field from a {@link MutablePointTree}. This way of writing points is faster than
    /// regular writes with {@link BKDWriter#add} since there is opportunity for reordering points
    /// before writing them to disk. This method does not use transient disk in order to reorder
    /// points.
    /// </summary>
    public long WriteField(Org.Apache.Lucene.Store.IndexOutput @out, string fieldName, MutablePointTree reader)
    {
        if (config.NumIndexDims() == 1)
        {
            return WriteField1Dim(@out, fieldName, reader);
        }
        else
        {
            return WriteFieldNDims(@out, fieldName, reader);
        }
    }

    /* In the 2+D case, we recursively pick the split dimension, compute the
     * median value and partition other values around it. */
    private long WriteFieldNDims(Org.Apache.Lucene.Store.IndexOutput @out, string fieldName, MutablePointTree values)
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
        long countPerLeaf = pointCount = values.Count();
        long innerNodeCount = 1;
        while (countPerLeaf > config.MaxPointsInLeafNode())
        {
            countPerLeaf = (countPerLeaf + 1) / 2;
            innerNodeCount *= 2;
        }

        int numLeaves = Math.ToIntExact(innerNodeCount);
        CheckMaxLeafNodeCount(numLeaves);
        byte[] splitPackedValues = new byte[numLeaves * (config.BytesPerDim() + 1)];
        long[] leafBlockFPs = new long[numLeaves];
        // compute the min/max for this slice
        DummyArrays.Fill(minPackedValue, (byte)(0xff));
        DummyArrays.Fill(maxPackedValue, (byte)(0));
        for (int i = 0; i < Math.ToIntExact(pointCount); ++i)
        {
            values.GetValue(i, scratchBytesRef1);
            for (int dim = 0; dim < config.NumIndexDims(); dim++)
            {
                int offset = dim * config.BytesPerDim();
                if (Arrays.CompareUnsigned(scratchBytesRef1.bytes, scratchBytesRef1.offset + offset, scratchBytesRef1.offset + offset + config.BytesPerDim(), minPackedValue, offset, offset + config.BytesPerDim()) < 0)
                {
                    Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + offset, minPackedValue, offset, config.BytesPerDim());
                }

                if (Arrays.CompareUnsigned(scratchBytesRef1.bytes, scratchBytesRef1.offset + offset, scratchBytesRef1.offset + offset + config.BytesPerDim(), maxPackedValue, offset, offset + config.BytesPerDim()) > 0)
                {
                    Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + offset, maxPackedValue, offset, config.BytesPerDim());
                }
            }

            docsSeen.Set(values.GetDocID(i));
        }

        Build(1, numLeaves, values, 0, Math.ToIntExact(pointCount), @out, minPackedValue, maxPackedValue, splitPackedValues, leafBlockFPs, new int[config.MaxPointsInLeafNode()]);
        long indexFP = @out.GetFilePointer();
        WriteIndex(@out, leafBlockFPs, splitPackedValues, Math.ToIntExact(countPerLeaf));
        return indexFP;
    }

    /* In the 1D case, we can simply sort points in ascending order and use the
     * same writing logic as we use at merge time. */
    private long WriteField1Dim(Org.Apache.Lucene.Store.IndexOutput @out, string fieldName, MutablePointTree reader)
    {
        MutablePointTreeReaderUtils.Sort(config, maxDoc, reader, 0, Math.ToIntExact(reader.Count));
        OneDimensionBKDWriter oneDimWriter = new OneDimensionBKDWriter(@out);
        reader.VisitDocValues(new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor());
        return oneDimWriter.Finish();
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
            oneDimWriter.Add(packedValue, docID);
        }

        public void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    private class OneDimensionBKDWriter
    {
        internal readonly Org.Apache.Lucene.Store.IndexOutput @out;
        internal readonly IList<long> leafBlockFPs = new List();
        internal readonly IList<byte[]> leafBlockStartValues = new List();
        internal readonly byte[] leafValues = new byte[this.pclass.config.MaxPointsInLeafNode() * this.pclass.config.PackedBytesLength()];
        internal readonly int[] leafDocs = new int[this.pclass.config.MaxPointsInLeafNode()];
        internal long valueCount;
        internal int leafCount;
        internal OneDimensionBKDWriter(Org.Apache.Lucene.Store.IndexOutput @out)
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
            this.@out = @out;
            lastPackedValue = new byte[this.pclass.config.PackedBytesLength()];
        }

        // for asserts
        internal readonly byte[] lastPackedValue;
        internal int lastDocID;
        internal virtual void Add(byte[] packedValue, int docID)
        {
            if (!(this.pclass.ValueInOrder(valueCount + leafCount, 0, lastPackedValue, packedValue, 0, docID, lastDocID)))
                Debug.Fail("ValueInOrder(valueCount+leafCount,0,lastPackedValue,packedValue,0,docID,lastDocID)");
            Array.Copy(packedValue, 0, leafValues, leafCount * this.pclass.config.PackedBytesLength(), this.pclass.config.PackedBytesLength());
            leafDocs[leafCount] = docID;
            this.pclass.docsSeen.Set(docID);
            leafCount++;
            if (valueCount > this.pclass.totalPointCount)
            {
                throw new InvalidOperationException("totalPointCount=" + this.pclass.totalPointCount + " was passed when we were created, but we just hit " + this.pclass.pointCount + " values");
            }

            if (leafCount == this.pclass.config.MaxPointsInLeafNode())
            {
                // We write a block once we hit exactly the max count ... this is different from
                // when we flush a new segment, where we write between max/2 and max per leaf block,
                // so merged segments will behave differently from newly flushed segments:
                WriteLeafBlock();
                leafCount = 0;
            }

            // only assign when asserts are enabled
            if (!((lastDocID = docID) >= 0))
                Debug.Fail("(lastDocID=docID)>=0");
        }

        public virtual long Finish()
        {
            if (leafCount > 0)
            {
                WriteLeafBlock();
                leafCount = 0;
            }

            if (valueCount == 0)
            {
                return -1;
            }

            this.pclass.pointCount = valueCount;
            long indexFP = @out.GetFilePointer();
            int numInnerNodes = leafBlockStartValues.Count;
            byte[] index = new byte[(1 + numInnerNodes) * (1 + this.pclass.config.BytesPerDim())];
            this.pclass.RotateToTree(1, 0, numInnerNodes, index, leafBlockStartValues);
            long[] arr = new long[leafBlockFPs.Count];
            for (int i = 0; i < leafBlockFPs.Count; i++)
            {
                arr[i] = leafBlockFPs[i];
            }

            WriteIndex(@out, arr, index, this.pclass.config.MaxPointsInLeafNode());
            return indexFP;
        }

        private void WriteLeafBlock()
        {
            if (!(leafCount != 0))
                Debug.Fail("leafCount!=0");
            if (valueCount == 0)
            {
                Array.Copy(leafValues, 0, this.pclass.minPackedValue, 0, this.pclass.config.PackedIndexBytesLength());
            }

            Array.Copy(leafValues, (leafCount - 1) * this.pclass.config.PackedBytesLength(), this.pclass.maxPackedValue, 0, this.pclass.config.PackedIndexBytesLength());
            valueCount += leafCount;
            if (leafBlockFPs.Count > 0)
            {
                // Save the first (minimum) value in each leaf block except the first, to build the split
                // value index in the end:
                leafBlockStartValues.Add(ArrayUtil.CopyOfSubArray(leafValues, 0, this.pclass.config.PackedBytesLength()));
            }

            leafBlockFPs.Add(@out.GetFilePointer());
            this.pclass.CheckMaxLeafNodeCount(leafBlockFPs.Count);
            DummyArrays.Fill(this.pclass.commonPrefixLengths, this.pclass.config.BytesPerDim());
            // Find per-dim common prefix:
            for (int dim = 0; dim < this.pclass.config.NumDims(); dim++)
            {
                int offset1 = dim * this.pclass.config.BytesPerDim();
                int offset2 = (leafCount - 1) * this.pclass.config.PackedBytesLength() + offset1;
                for (int j = 0; j < this.pclass.commonPrefixLengths[dim]; j++)
                {
                    if (leafValues[offset1 + j] != leafValues[offset2 + j])
                    {
                        this.pclass.commonPrefixLengths[dim] = j;
                        break;
                    }
                }
            }

            this.pclass.WriteLeafBlockDocs(@out, leafDocs, 0, leafCount);
            IntFunction<BytesRef> packedValues = new AnonymousIntFunction(this);
            if (!(ValuesInOrderAndBounds(leafCount, 0, ArrayUtil.CopyOfSubArray(leafValues, 0, this.pclass.config.PackedBytesLength()), ArrayUtil.CopyOfSubArray(leafValues, (leafCount - 1) * this.pclass.config.PackedBytesLength(), leafCount * this.pclass.config.PackedBytesLength()), packedValues, leafDocs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(leafCount,0,ArrayUtil.CopyOfSubArray(leafValues,0,config.PackedBytesLength()),ArrayUtil.CopyOfSubArray(leafValues,(leafCount-1)*config.PackedBytesLength(),leafCount*config.PackedBytesLength()),packedValues,leafDocs,0)");
            this.pclass.WriteLeafBlockPackedValues(@out, this.pclass.commonPrefixLengths, leafCount, 0, packedValues);
        }

        private sealed class AnonymousIntFunction : IntFunction<BytesRef>
        {
            internal readonly BytesRef scratch = new BytesRef();
            AnonymousIntFunction()
            {
                scratch.length = this.pclass.pclass.config.PackedBytesLength();
                scratch.bytes = this.pclass.leafValues;
            }

            public BytesRef Apply(int i)
            {
                scratch.offset = this.pclass.pclass.config.PackedBytesLength() * i;
                return scratch;
            }

            private readonly OneDimensionBKDWriter pclass;
            public AnonymousIntFunction(OneDimensionBKDWriter pclass)
            {
                this.pclass = pclass;
            }
        }

        private readonly SimpleTextBKDWriter pclass;
        private readonly SimpleTextBKDWriter pclass;
    }

    // TODO: there must be a simpler way?
    private void RotateToTree(int nodeID, int offset, int count, byte[] index, IList<byte[]> leafBlockStartValues)
    {
        // System.out.println("ROTATE: nodeID=" + nodeID + " offset=" + offset + " count=" + count + "
        // bpd=" + config.bytesPerDim() + " index.length=" + index.length);
        if (count == 1)
        {
            // Leaf index node
            // System.out.println("  leaf index node");
            // System.out.println("  index[" + nodeID + "] = blockStartValues[" + offset + "]");
            Array.Copy(leafBlockStartValues[offset], 0, index, nodeID * (1 + config.BytesPerDim()) + 1, config.BytesPerDim());
        }
        else if (count > 1)
        {
            // Internal index node: binary partition of count
            int countAtLevel = 1;
            int totalCount = 0;
            while (true)
            {
                int countLeft = count - totalCount;
                // System.out.println("    cycle countLeft=" + countLeft + " coutAtLevel=" + countAtLevel);
                if (countLeft <= countAtLevel)
                {
                    // This is the last level, possibly partially filled:
                    int lastLeftCount = Math.Min(countAtLevel / 2, countLeft);
                    if (!(lastLeftCount >= 0))
                        Debug.Fail("lastLeftCount>=0");
                    int leftHalf = (totalCount - 1) / 2 + lastLeftCount;
                    int rootOffset = offset + leftHalf;
                    Array.Copy(leafBlockStartValues[rootOffset], 0, index, nodeID * (1 + config.BytesPerDim()) + 1, config.BytesPerDim());
                    // System.out.println("  index[" + nodeID + "] = blockStartValues[" + rootOffset + "]");
                    // TODO: we could optimize/specialize, when we know it's simply fully balanced binary tree
                    // under here, to save this while loop on each recursion
                    // Recurse left
                    RotateToTree(2 * nodeID, offset, leftHalf, index, leafBlockStartValues);
                    // Recurse right
                    RotateToTree(2 * nodeID + 1, rootOffset + 1, count - leftHalf - 1, index, leafBlockStartValues);
                    return;
                }

                totalCount += countAtLevel;
                countAtLevel *= 2;
            }
        }
        else
        {
            if (!(count == 0))
                Debug.Fail("count==0");
        }
    }

    private void CheckMaxLeafNodeCount(int numLeaves)
    {
        if ((1 + config.BytesPerDim()) * (long)(numLeaves) > ArrayUtil.MAX_ARRAY_LENGTH)
        {
            throw new InvalidOperationException("too many nodes; increase config.maxPointsInLeafNode() (currently " + config.MaxPointsInLeafNode() + ") and reindex");
        }
    }

    /// <summary>
    /// Writes the BKD tree to the provided {@link IndexOutput} and returns the file offset where index
    /// was written.
    /// </summary>
    public long Finish(Org.Apache.Lucene.Store.IndexOutput @out)
    {
        // System.out.println("\nBKDTreeWriter.finish pointCount=" + pointCount + " out=" + out + "
        // heapWriter=" + heapPointWriter);
        // TODO: specialize the 1D case?  it's much faster at indexing time (no partitioning on
        // recurse...)
        // Catch user silliness:
        if (pointCount == 0)
        {
            throw new InvalidOperationException("must index at least one point");
        }

        // Catch user silliness:
        if (finished == true)
        {
            throw new InvalidOperationException("already finished");
        }

        // mark as finished
        finished = true;
        pointWriter.Dispose();
        BKDRadixSelector.PathSlice points = new BKDRadixSelector.PathSlice(pointWriter, 0, pointCount);
        // clean up pointers
        tempInput = null;
        pointWriter = null;
        long countPerLeaf = pointCount;
        long innerNodeCount = 1;
        while (countPerLeaf > config.MaxPointsInLeafNode())
        {
            countPerLeaf = (countPerLeaf + 1) / 2;
            innerNodeCount *= 2;
        }

        int numLeaves = (int)(innerNodeCount);
        CheckMaxLeafNodeCount(numLeaves);
        // NOTE: we could save the 1+ here, to use a bit less heap at search time, but then we'd need a
        // somewhat costly check at each
        // step of the recursion to recompute the split dim:
        // Indexed by nodeID, but first (root) nodeID is 1.  We do 1+ because the lead byte at each
        // recursion says which dim we split on.
        byte[] splitPackedValues = new byte[Math.MultiplyExact(numLeaves, 1 + config.BytesPerDim())];
        // +1 because leaf count is power of 2 (e.g. 8), and innerNodeCount is power of 2 minus 1 (e.g.
        // 7)
        long[] leafBlockFPs = new long[numLeaves];
        // Make sure the math above "worked":
        if (!(pointCount / numLeaves <= config.MaxPointsInLeafNode()))
            Debug.Fail("pointCount=" + pointCount + " numLeaves=" + numLeaves + " config.maxPointsInLeafNode()=" + config.MaxPointsInLeafNode());
        // We re-use the selector so we do not need to create an object every time.
        BKDRadixSelector radixSelector = new BKDRadixSelector(config, maxPointsSortInHeap, tempDir, tempFileNamePrefix);
        bool success = false;
        try
        {
            Build(1, numLeaves, points, @out, radixSelector, minPackedValue, maxPackedValue, splitPackedValues, leafBlockFPs, new int[config.MaxPointsInLeafNode()]);
            // If no exception, we should have cleaned everything up:
            if (!(tempDir.GetCreatedFiles().IsEmpty()))
                Debug.Fail("tempDir.GetCreatedFiles().IsEmpty()");
            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.DeleteFilesIgnoringExceptions(tempDir, tempDir.GetCreatedFiles());
            }
        }

        // Write index:
        long indexFP = @out.GetFilePointer();
        WriteIndex(@out, leafBlockFPs, splitPackedValues, Math.ToIntExact(countPerLeaf));
        return indexFP;
    }

    /// <summary>
    /// Subclass can change how it writes the index.
    /// </summary>
    private void WriteIndex(Org.Apache.Lucene.Store.IndexOutput @out, long[] leafBlockFPs, byte[] splitPackedValues, int maxPointsInLeafNode)
    {
        Write(@out, NUM_DATA_DIMS);
        WriteInt(@out, config.NumDims());
        Newline(@out);
        Write(@out, NUM_INDEX_DIMS);
        WriteInt(@out, config.NumIndexDims());
        Newline(@out);
        Write(@out, BYTES_PER_DIM);
        WriteInt(@out, config.BytesPerDim());
        Newline(@out);
        Write(@out, MAX_LEAF_POINTS);
        WriteInt(@out, maxPointsInLeafNode);
        Newline(@out);
        Write(@out, INDEX_COUNT);
        WriteInt(@out, leafBlockFPs.Length);
        Newline(@out);
        Write(@out, MIN_VALUE);
        BytesRef br = new BytesRef(minPackedValue, 0, minPackedValue.Length);
        Write(@out, br.ToString());
        Newline(@out);
        Write(@out, MAX_VALUE);
        br = new BytesRef(maxPackedValue, 0, maxPackedValue.Length);
        Write(@out, br.ToString());
        Newline(@out);
        Write(@out, POINT_COUNT);
        WriteLong(@out, pointCount);
        Newline(@out);
        Write(@out, DOC_COUNT);
        WriteInt(@out, docsSeen.Cardinality());
        Newline(@out);
        for (int i = 0; i < leafBlockFPs.Length; i++)
        {
            Write(@out, BLOCK_FP);
            WriteLong(@out, leafBlockFPs[i]);
            Newline(@out);
        }

        if (!((splitPackedValues.Length % (1 + config.BytesPerDim())) == 0))
            Debug.Fail("(splitPackedValues.length%(1+config.BytesPerDim()))==0");
        int count = splitPackedValues.Length / (1 + config.BytesPerDim());
        if (!(count == leafBlockFPs.Length))
            Debug.Fail("count==leafBlockFPs.length");
        Write(@out, SPLIT_COUNT);
        WriteInt(@out, count);
        Newline(@out);
        for (int i = 0; i < count; i++)
        {
            Write(@out, SPLIT_DIM);
            WriteInt(@out, splitPackedValues[i * (1 + config.BytesPerDim())] & 0xff);
            Newline(@out);
            Write(@out, SPLIT_VALUE);
            br = new BytesRef(splitPackedValues, 1 + (i * (1 + config.BytesPerDim())), config.BytesPerDim());
            Write(@out, br.ToString());
            Newline(@out);
        }
    }

    protected void WriteLeafBlockDocs(Org.Apache.Lucene.Store.IndexOutput @out, int[] docIDs, int start, int count)
    {
        Write(@out, BLOCK_COUNT);
        WriteInt(@out, count);
        Newline(@out);
        for (int i = 0; i < count; i++)
        {
            Write(@out, BLOCK_DOC_ID);
            WriteInt(@out, docIDs[start + i]);
            Newline(@out);
        }
    }

    protected void WriteLeafBlockPackedValues(Org.Apache.Lucene.Store.IndexOutput @out, int[] commonPrefixLengths, int count, int sortedDim, IntFunction<BytesRef> packedValues)
    {
        for (int i = 0; i < count; ++i)
        {
            BytesRef packedValue = packedValues.Apply(i);
            // NOTE: we don't do prefix coding, so we ignore commonPrefixLengths
            Write(@out, BLOCK_VALUE);
            Write(@out, packedValue.ToString());
            Newline(@out);
        }
    }

    public void Dispose()
    {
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
        if (writer is OfflinePointWriter)
        {
            // We are reading from a temp file; go verify the checksum:
            string tempFileName = ((OfflinePointWriter)(writer)).name;
            using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = tempDir.OpenChecksumInput(tempFileName))
            {
                CodecUtil.CheckFooter(@in, priorException);
            }
        }

        // We are reading from heap; nothing to add:
        throw IOUtils.RethrowAlways(priorException);
    }

    /// <summary>
    /// Called only in assert
    /// </summary>
    private bool ValueInBounds(BytesRef packedValue, byte[] minPackedValue, byte[] maxPackedValue)
    {
        for (int dim = 0; dim < config.NumIndexDims(); dim++)
        {
            int offset = config.BytesPerDim() * dim;
            if (Arrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), minPackedValue, offset, offset + config.BytesPerDim()) < 0)
            {
                return false;
            }

            if (Arrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), maxPackedValue, offset, offset + config.BytesPerDim()) > 0)
            {
                return false;
            }
        }

        return true;
    }

    protected int Split(byte[] minPackedValue, byte[] maxPackedValue)
    {
        // Find which dim has the largest span so we can split on it:
        int splitDim = -1;
        for (int dim = 0; dim < config.NumIndexDims(); dim++)
        {
            NumericUtils.Subtract(config.BytesPerDim(), dim, maxPackedValue, minPackedValue, scratchDiff);
            if (splitDim == -1 || DummyArrays.CompareUnsigned(scratchDiff, 0, config.BytesPerDim(), scratch1, 0, config.BytesPerDim()) > 0)
            {
                Array.Copy(scratchDiff, 0, scratch1, 0, config.BytesPerDim());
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
        int count = Math.ToIntExact(source.Count());
        try
        {
            using (PointReader reader = source.GetReader(0, count))
            using (HeapPointWriter writer = new HeapPointWriter(config, count))
            {
                for (int i = 0; i < count; i++)
                {
                    bool hasNext = reader.Next();
                    if (!(hasNext))
                        Debug.Fail("hasNext");
                    writer.Append(reader.PointValue());
                }

                return writer;
            }
        }
        catch (Exception t)
        {
            throw VerifyChecksum(t, source);
        }
    }

    /* Recursively reorders the provided reader and writes the bkd-tree on the fly. */
    private void Build(int nodeID, int leafNodeOffset, MutablePointTree reader, int from, int to, Org.Apache.Lucene.Store.IndexOutput @out, byte[] minPackedValue, byte[] maxPackedValue, byte[] splitPackedValues, long[] leafBlockFPs, int[] spareDocIds)
    {
        if (nodeID >= leafNodeOffset)
        {
            // leaf node
            int count = to - from;
            if (!(count <= config.MaxPointsInLeafNode()))
                Debug.Fail("count<=config.MaxPointsInLeafNode()");
            // Compute common prefixes
            DummyArrays.Fill(commonPrefixLengths, config.BytesPerDim());
            reader.GetValue(from, scratchBytesRef1);
            for (int i = from + 1; i < to; ++i)
            {
                reader.GetValue(i, scratchBytesRef2);
                for (int dim = 0; dim < config.NumDims(); dim++)
                {
                    int offset = dim * config.BytesPerDim();
                    for (int j = 0; j < commonPrefixLengths[dim]; j++)
                    {
                        if (scratchBytesRef1.bytes[scratchBytesRef1.offset + offset + j] != scratchBytesRef2.bytes[scratchBytesRef2.offset + offset + j])
                        {
                            commonPrefixLengths[dim] = j;
                            break;
                        }
                    }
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
                        byte b = reader.GetByteAt(i, dim * config.BytesPerDim() + commonPrefixLengths[dim]);
                        usedBytes[dim].Set((uint)(b));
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
            // Save the block file pointer:
            leafBlockFPs[nodeID - leafNodeOffset] = @out.GetFilePointer();
            // Write doc IDs
            int[] docIDs = spareDocIds;
            for (int i = from; i < to; ++i)
            {
                docIDs[i - from] = reader.GetDocID(i);
            }

            WriteLeafBlockDocs(@out, docIDs, 0, count);
            // Write the common prefixes:
            reader.GetValue(from, scratchBytesRef1);
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset, scratch1, 0, config.PackedBytesLength());
            // Write the full values:
            IntFunction<BytesRef> packedValues = new AnonymousIntFunction1(this, reader, from);
            if (!(ValuesInOrderAndBounds(count, sortedDim, minPackedValue, maxPackedValue, packedValues, docIDs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(count,sortedDim,minPackedValue,maxPackedValue,packedValues,docIDs,0)");
            WriteLeafBlockPackedValues(@out, commonPrefixLengths, count, sortedDim, packedValues);
        }
        else
        {
            // inner node
            // compute the split dimension and partition around it
            int splitDim = Split(minPackedValue, maxPackedValue);
            int mid = (from + to + 1) >>> 1;
            int commonPrefixLen = config.BytesPerDim();
            for (int i = 0; i < config.BytesPerDim(); ++i)
            {
                if (minPackedValue[splitDim * config.BytesPerDim() + i] != maxPackedValue[splitDim * config.BytesPerDim() + i])
                {
                    commonPrefixLen = i;
                    break;
                }
            }

            MutablePointTreeReaderUtils.Partition(config, maxDoc, splitDim, commonPrefixLen, reader, from, to, mid, scratchBytesRef1, scratchBytesRef2);
            // set the split value
            int address = nodeID * (1 + config.BytesPerDim());
            splitPackedValues[address] = (byte)(splitDim);
            reader.GetValue(mid, scratchBytesRef1);
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), splitPackedValues, address + 1, config.BytesPerDim());
            byte[] minSplitPackedValue = ArrayUtil.CopyOfSubArray(minPackedValue, 0, config.PackedIndexBytesLength());
            byte[] maxSplitPackedValue = ArrayUtil.CopyOfSubArray(maxPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), minSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            Array.Copy(scratchBytesRef1.bytes, scratchBytesRef1.offset + splitDim * config.BytesPerDim(), maxSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            // recurse
            Build(nodeID * 2, leafNodeOffset, reader, from, mid, @out, minPackedValue, maxSplitPackedValue, splitPackedValues, leafBlockFPs, spareDocIds);
            Build(nodeID * 2 + 1, leafNodeOffset, reader, mid, to, @out, minSplitPackedValue, maxPackedValue, splitPackedValues, leafBlockFPs, spareDocIds);
        }
    }

    private sealed class AnonymousIntFunction1 : IntFunction<BytesRef>
    {
        public BytesRef Apply(int i)
        {
            reader.GetValue(from + i, this.pclass.scratchBytesRef1);
            return this.pclass.scratchBytesRef1;
        }

        private readonly SimpleTextBKDWriter pclass;
        private readonly MutablePointTree reader;
        private readonly int from;
        public AnonymousIntFunction1(SimpleTextBKDWriter pclass, MutablePointTree reader, int from)
        {
            this.pclass = pclass;
            this.reader = reader;
            this.from = from;
        }
    }

    /// <summary>
    /// The array (sized numDims) of PathSlice describe the cell we have currently recursed to.
    /// </summary>
    private void Build(int nodeID, int leafNodeOffset, BKDRadixSelector.PathSlice points, Org.Apache.Lucene.Store.IndexOutput @out, BKDRadixSelector radixSelector, byte[] minPackedValue, byte[] maxPackedValue, byte[] splitPackedValues, long[] leafBlockFPs, int[] spareDocIds)
    {
        if (nodeID >= leafNodeOffset)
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
            // we store common prefix on scratch1
            ComputeCommonPrefixLength(heapSource, scratch1);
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
                    for (int i = 0; i < heapSource.Count(); ++i)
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
            // Save the block file pointer:
            leafBlockFPs[nodeID - leafNodeOffset] = @out.GetFilePointer();
            // System.out.println("  write leaf block @ fp=" + out.getFilePointer());
            // Write docIDs first, as their own chunk, so that at intersect time we can add all docIDs w/o
            // loading the values:
            int count = to - from;
            if (!(count > 0))
                Debug.Fail("nodeID=" + nodeID + " leafNodeOffset=" + leafNodeOffset);
            // Write doc IDs
            int[] docIDs = spareDocIds;
            for (int i = 0; i < count; i++)
            {
                docIDs[i] = heapSource.GetPackedValueSlice(from + i).DocID();
            }

            WriteLeafBlockDocs(@out, spareDocIds, 0, count);
            // TODO: minor opto: we don't really have to write the actual common prefixes, because
            // BKDReader on recursing can regenerate it for us
            // from the index, much like how terms dict does so from the FST:
            // Write the full values:
            IntFunction<BytesRef> packedValues = new AnonymousIntFunction2(this, heapSource, from);
            if (!(ValuesInOrderAndBounds(count, sortedDim, minPackedValue, maxPackedValue, packedValues, docIDs, 0)))
                Debug.Fail("ValuesInOrderAndBounds(count,sortedDim,minPackedValue,maxPackedValue,packedValues,docIDs,0)");
            WriteLeafBlockPackedValues(@out, commonPrefixLengths, count, sortedDim, packedValues);
        }
        else
        {
            int splitDim;
            if (config.NumIndexDims() > 1)
            {
                splitDim = Split(minPackedValue, maxPackedValue);
            }
            else
            {
                splitDim = 0;
            }

            if (!(nodeID < splitPackedValues.Length))
                Debug.Fail("nodeID=" + nodeID + " splitValues.length=" + splitPackedValues.Length);
            // How many points will be in the left tree:
            long rightCount = points.Count() / 2;
            long leftCount = points.Count() - rightCount;
            int commonPrefixLen = DummyArrays.Mismatch(minPackedValue, splitDim * config.BytesPerDim(), splitDim * config.BytesPerDim() + config.BytesPerDim(), maxPackedValue, splitDim * config.BytesPerDim(), splitDim * config.BytesPerDim() + config.BytesPerDim());
            if (commonPrefixLen == -1)
            {
                commonPrefixLen = config.BytesPerDim();
            }

            BKDRadixSelector.PathSlice[] pathSlices = new BKDRadixSelector.PathSlice[2];
            byte[] splitValue = radixSelector.Select(points, pathSlices, points.Start(), points.Start() + points.Count(), points.Start() + leftCount, splitDim, commonPrefixLen);
            int address = nodeID * (1 + config.BytesPerDim());
            splitPackedValues[address] = (byte)(splitDim);
            Array.Copy(splitValue, 0, splitPackedValues, address + 1, config.BytesPerDim());
            byte[] minSplitPackedValue = new byte[config.PackedIndexBytesLength()];
            Array.Copy(minPackedValue, 0, minSplitPackedValue, 0, config.PackedIndexBytesLength());
            byte[] maxSplitPackedValue = new byte[config.PackedIndexBytesLength()];
            Array.Copy(maxPackedValue, 0, maxSplitPackedValue, 0, config.PackedIndexBytesLength());
            Array.Copy(splitValue, 0, minSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            Array.Copy(splitValue, 0, maxSplitPackedValue, splitDim * config.BytesPerDim(), config.BytesPerDim());
            // Recurse on left tree:
            Build(2 * nodeID, leafNodeOffset, pathSlices[0], @out, radixSelector, minPackedValue, maxSplitPackedValue, splitPackedValues, leafBlockFPs, spareDocIds);
            // TODO: we could "tail recurse" here?  have our parent discard its refs as we recurse right?
            // Recurse on right tree:
            Build(2 * nodeID + 1, leafNodeOffset, pathSlices[1], @out, radixSelector, minSplitPackedValue, maxPackedValue, splitPackedValues, leafBlockFPs, spareDocIds);
        }
    }

    private sealed class AnonymousIntFunction2 : IntFunction<BytesRef>
    {
        internal readonly BytesRef scratch = new BytesRef();
        AnonymousIntFunction2()
        {
            scratch.length = this.pclass.config.PackedBytesLength();
        }

        public BytesRef Apply(int i)
        {
            PointValue value = heapSource.GetPackedValueSlice(from + i);
            return value.PackedValue();
        }

        private readonly SimpleTextBKDWriter pclass;
        private readonly // Leaf node: write block
        // We can write the block in any order so by default we write it sorted by the dimension that
        // has the
        // least number of unique bytes at commonPrefixLengths[dim], which makes compression more
        // efficient
        HeapPointWriter heapSource;
        private readonly int from;
        public AnonymousIntFunction2(SimpleTextBKDWriter pclass, // Leaf node: write block
        // We can write the block in any order so by default we write it sorted by the dimension that
        // has the
        // least number of unique bytes at commonPrefixLengths[dim], which makes compression more
        // efficient
        HeapPointWriter heapSource, int from)
        {
            this.pclass = pclass;
            this.heapSource = heapSource;
            this.from = from;
        }
    }

    private void ComputeCommonPrefixLength(HeapPointWriter heapPointWriter, byte[] commonPrefix)
    {
        DummyArrays.Fill(commonPrefixLengths, config.BytesPerDim());
        PointValue value = heapPointWriter.GetPackedValueSlice(0);
        BytesRef packedValue = value.PackedValue();
        for (int dim = 0; dim < config.NumDims(); dim++)
        {
            Array.Copy(packedValue.bytes, packedValue.offset + dim * config.BytesPerDim(), commonPrefix, dim * config.BytesPerDim(), config.BytesPerDim());
        }

        for (int i = 1; i < heapPointWriter.Count(); i++)
        {
            value = heapPointWriter.GetPackedValueSlice(i);
            packedValue = value.PackedValue();
            for (int dim = 0; dim < config.NumDims(); dim++)
            {
                if (commonPrefixLengths[dim] != 0)
                {
                    int j = DummyArrays.Mismatch(commonPrefix, dim * config.BytesPerDim(), dim * config.BytesPerDim() + commonPrefixLengths[dim], packedValue.bytes, packedValue.offset + dim * config.BytesPerDim(), packedValue.offset + dim * config.BytesPerDim() + commonPrefixLengths[dim]);
                    if (j != -1)
                    {
                        commonPrefixLengths[dim] = j;
                    }
                }
            }
        }
    }

    // only called from assert
    private bool ValuesInOrderAndBounds(int count, int sortedDim, byte[] minPackedValue, byte[] maxPackedValue, IntFunction<BytesRef> values, int[] docs, int docsOffset)
    {
        byte[] lastPackedValue = new byte[config.PackedBytesLength()];
        int lastDoc = -1;
        for (int i = 0; i < count; i++)
        {
            BytesRef packedValue = values.Apply(i);
            if (!(packedValue.length == config.PackedBytesLength()))
                Debug.Fail("packedValue.length==config.PackedBytesLength()");
            if (!(ValueInOrder(i, sortedDim, lastPackedValue, packedValue.bytes, packedValue.offset, docs[docsOffset + i], lastDoc)))
                Debug.Fail("ValueInOrder(i,sortedDim,lastPackedValue,packedValue.bytes,packedValue.offset,docs[docsOffset+i],lastDoc)");
            lastDoc = docs[docsOffset + i];
            // Make sure this value does in fact fall within this leaf cell:
            if (!(ValueInBounds(packedValue, minPackedValue, maxPackedValue)))
                Debug.Fail("ValueInBounds(packedValue,minPackedValue,maxPackedValue)");
        }

        return true;
    }

    // only called from assert
    private bool ValueInOrder(long ord, int sortedDim, byte[] lastPackedValue, byte[] packedValue, int packedValueOffset, int doc, int lastDoc)
    {
        int dimOffset = sortedDim * config.BytesPerDim();
        if (ord > 0)
        {
            int cmp = DummyArrays.CompareUnsigned(lastPackedValue, dimOffset, dimOffset + config.BytesPerDim(), packedValue, packedValueOffset + dimOffset, packedValueOffset + dimOffset + config.BytesPerDim());
            if (cmp > 0)
            {
                throw new InvalidOperationException("values out of order: last value=" + new BytesRef(lastPackedValue) + " current value=" + new BytesRef(packedValue, packedValueOffset, config.PackedBytesLength()) + " ord=" + ord + " sortedDim=" + sortedDim);
            }

            if (cmp == 0 && config.NumDims() > config.NumIndexDims())
            {
                int dataOffset = config.NumIndexDims() * config.BytesPerDim();
                cmp = DummyArrays.CompareUnsigned(lastPackedValue, dataOffset, config.PackedBytesLength(), packedValue, packedValueOffset + dataOffset, packedValueOffset + config.PackedBytesLength());
                if (cmp > 0)
                {
                    throw new InvalidOperationException("data values out of order: last value=" + new BytesRef(lastPackedValue) + " current value=" + new BytesRef(packedValue, packedValueOffset, config.PackedBytesLength()) + " ord=" + ord);
                }
            }

            if (cmp == 0 && doc < lastDoc)
            {
                throw new InvalidOperationException("docs out of order: last doc=" + lastDoc + " current doc=" + doc + " ord=" + ord + " sortedDim=" + sortedDim);
            }
        }

        Array.Copy(packedValue, packedValueOffset, lastPackedValue, 0, config.PackedBytesLength());
        return true;
    }

    private void Write(Org.Apache.Lucene.Store.IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void WriteInt(Org.Apache.Lucene.Store.IndexOutput @out, int x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x), scratch);
    }

    private void WriteLong(Org.Apache.Lucene.Store.IndexOutput @out, long x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x), scratch);
    }

    private void Write(Org.Apache.Lucene.Store.IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(Org.Apache.Lucene.Store.IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}

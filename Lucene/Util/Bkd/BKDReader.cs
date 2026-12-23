using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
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
public class BKDReader : PointValues
{
    internal readonly BKDConfig config;
    internal readonly int numLeaves;
    internal readonly IndexInput @in;
    internal readonly byte[] minPackedValue;
    internal readonly byte[] maxPackedValue;
    internal readonly long pointCount;
    internal readonly int docCount;
    internal readonly int version;
    internal readonly long minLeafBlockFP;
    private readonly long indexStartPointer;
    private readonly int numIndexBytes;
    private readonly IndexInput indexIn;
    // if true, the tree is a legacy balanced tree
    private readonly bool isTreeBalanced;
    /// <summary>
    /// Caller must pre-seek the provided {@link IndexInput} to the index location that {@link
    /// BKDWriter#finish} returned. BKD tree is always stored off-heap.
    /// </summary>
    public BKDReader(IndexInput metaIn, IndexInput indexIn, IndexInput dataIn)
    {
        version = CodecUtil.CheckHeader(metaIn, BKDWriter.CODEC_NAME, BKDWriter.VERSION_START, BKDWriter.VERSION_CURRENT);
        int numDims = metaIn.ReadVInt();
        int numIndexDims;
        if (version >= BKDWriter.VERSION_SELECTIVE_INDEXING)
        {
            numIndexDims = metaIn.ReadVInt();
        }
        else
        {
            numIndexDims = numDims;
        }

        int maxPointsInLeafNode = metaIn.ReadVInt();
        int bytesPerDim = metaIn.ReadVInt();
        config = BKDConfig.Of(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
        // Read index:
        numLeaves = metaIn.ReadVInt();
        if (Asserts.Enabled && !(numLeaves > 0))
            throw new InvalidOperationException("numLeaves>0");
        byte[] minPackedValue = new byte[config.PackedIndexBytesLength()];
        byte[] maxPackedValue = new byte[config.PackedIndexBytesLength()];
        metaIn.ReadBytes(minPackedValue, 0, config.PackedIndexBytesLength());
        metaIn.ReadBytes(maxPackedValue, 0, config.PackedIndexBytesLength());
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(config.bytesPerDim);
        for (int dim = 0; dim < config.numIndexDims; dim++)
        {
            if (comparator(minPackedValue, dim * config.bytesPerDim, maxPackedValue, dim * config.bytesPerDim) > 0)
            {
                throw new Lucene.Index.CorruptIndexException("minPackedValue " + new BytesRef(minPackedValue) + " is > maxPackedValue " + new BytesRef(maxPackedValue) + " for dim=" + dim, metaIn);
            }
        }

        this.minPackedValue = minPackedValue;
        if (DummyArrays.Equals(maxPackedValue, minPackedValue))
        {
            // save heap for edge case of only a single value
            this.maxPackedValue = minPackedValue;
        }
        else
        {
            this.maxPackedValue = maxPackedValue;
        }

        pointCount = metaIn.ReadVLong();
        docCount = metaIn.ReadVInt();
        numIndexBytes = metaIn.ReadVInt();
        if (version >= BKDWriter.VERSION_META_FILE)
        {
            minLeafBlockFP = metaIn.ReadLong();
            indexStartPointer = metaIn.ReadLong();
        }
        else
        {
            indexStartPointer = indexIn.GetFilePointer();
            minLeafBlockFP = indexIn.ReadVLong();
            indexIn.Seek(indexStartPointer);
        }

        this.indexIn = indexIn;
        this.@in = dataIn;
        // for only one leaf, balanced and unbalanced trees can be handled the same way
        // we set it to unbalanced.
        this.isTreeBalanced = numLeaves != 1 && IsTreeBalanced();
    }

    private bool IsTreeBalanced()
    {
        if (version >= BKDWriter.VERSION_META_FILE)
        {
            // since lucene 8.6 all trees are unbalanced.
            return false;
        }

        if (config.numDims > 1)
        {
            // high dimensional tree in pre-8.6 indices are balanced.
            if (Asserts.Enabled && !(1 << MathUtil.Log(numLeaves, 2) == numLeaves))
                throw new InvalidOperationException("1<<MathUtil.Log(numLeaves,2)==numLeaves");
            return true;
        }

        if (1 << MathUtil.Log(numLeaves, 2) != numLeaves)
        {
            // if we don't have enough leaves to fill the last level then it is unbalanced
            return false;
        }

        // count of the last node for unbalanced trees
        int lastLeafNodePointCount = checked((int)(pointCount % config.maxPointsInLeafNode));
        // navigate to last node
        Lucene.Index.PointValues.PointTree pointTree = GetPointTree();
        do
        {
            while (pointTree.MoveToSibling())
            {
            }
        }
        while (pointTree.MoveToChild());
        // count number of docs in the node
        int[] count = new int[]
        {
            0
        };
        pointTree.VisitDocIDs(new AnonymousLuceneIndexPointValuesIntersectVisitor(count));
        return count[0] != lastLeafNodePointCount;
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private int[] count;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(int[] count)
        {
            this.count = count;
        }

        public override void Visit(int docID)
        {
            count[0]++;
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                Visit(docID);
            }
        }

        public override void Visit(IntsRef @ref)
        {
            count[0] += @ref.length;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            throw new InvalidOperationException();
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            throw new InvalidOperationException();
        }
    }

    public override Lucene.Index.PointValues.PointTree GetPointTree()
    {
        return new BKDPointTree(indexIn.Slice("packedIndex", indexStartPointer, numIndexBytes), this.@in.Clone(), config, numLeaves, version, pointCount, minPackedValue, maxPackedValue, isTreeBalanced);
    }

    private class BKDPointTree : Lucene.Index.PointValues.PointTree
    {
        private int nodeID;
        // during clone, the node root can be different to 1
        private readonly int nodeRoot;
        // level is 1-based so that we can do level-1 w/o checking each time:
        private int level;
        // used to read the packed tree off-heap
        private readonly IndexInput innerNodes;
        // used to read the packed leaves off-heap
        private readonly IndexInput leafNodes;
        // holds the minimum (left most) leaf block file pointer for each level we've recursed to:
        private readonly long[] leafBlockFPStack;
        // holds the address, in the off-heap index, after reading the node data of each level:
        private readonly int[] readNodeDataPositions;
        // holds the address, in the off-heap index, of the right-node of each level:
        private readonly int[] rightNodePositions;
        // holds the splitDim position for each level:
        private readonly int[] splitDimsPos;
        // true if the per-dim delta we read for the node at this level is a negative offset vs. the
        // last split on this dim; this is a packed
        // 2D array, i.e. to access array[level][dim] you read from negativeDeltas[level*numDims+dim].
        // this will be true if the last time we
        // split on this dimension, we next pushed to the left sub-tree:
        private readonly bool[] negativeDeltas;
        // holds the packed per-level split values
        private readonly byte[][] splitValuesStack;
        // holds the min / max value of the current node.
        private readonly byte[] minPackedValue, maxPackedValue;
        // holds the previous value of the split dimension
        private readonly byte[][] splitDimValueStack;
        // tree parameters
        private readonly BKDConfig config;
        // number of leaves
        private readonly int leafNodeOffset;
        // version of the index
        private readonly int version;
        // total number of points
        internal readonly long pointCount;
        // last node might not be fully populated
        private readonly int lastLeafNodePointCount;
        // right most leaf node ID
        private readonly int rightMostLeafNode;
        // helper objects for reading doc values
        private readonly byte[] scratchDataPackedValue, scratchMinIndexPackedValue, scratchMaxIndexPackedValue;
        private readonly int[] commonPrefixLengths;
        private readonly BKDReaderDocIDSetIterator scratchIterator;
        private readonly DocIdsWriter docIdsWriter;
        // if true the tree is balanced, otherwise unbalanced
        private readonly bool isTreeBalanced;
        private readonly IntsRef scratchIntsRef = new IntsRef();
        internal BKDPointTree()
        {
            if (Asserts.Enabled && !(scratchIntsRef.offset == 0))
                throw new InvalidOperationException("scratchIntsRef.offset==0");
        }

        internal BKDPointTree(IndexInput innerNodes, IndexInput leafNodes, BKDConfig config, int numLeaves, int version, long pointCount, byte[] minPackedValue, byte[] maxPackedValue, bool isTreeBalanced) : this(innerNodes, leafNodes, config, numLeaves, version, pointCount, 1, 1, minPackedValue, maxPackedValue, new BKDReaderDocIDSetIterator(config.maxPointsInLeafNode, version), new byte[config.PackedBytesLength()], new byte[config.PackedIndexBytesLength()], new byte[config.PackedIndexBytesLength()], new int[config.numDims], isTreeBalanced)
        {
            // read root node
            ReadNodeData(false);
        }

        private BKDPointTree(IndexInput innerNodes, IndexInput leafNodes, BKDConfig config, int numLeaves, int version, long pointCount, int nodeID, int level, byte[] minPackedValue, byte[] maxPackedValue, BKDReaderDocIDSetIterator scratchIterator, byte[] scratchDataPackedValue, byte[] scratchMinIndexPackedValue, byte[] scratchMaxIndexPackedValue, int[] commonPrefixLengths, bool isTreeBalanced)
        {
            this.config = config;
            this.version = version;
            this.nodeID = nodeID;
            this.nodeRoot = nodeID;
            this.level = level;
            this.isTreeBalanced = isTreeBalanced;
            leafNodeOffset = numLeaves;
            this.innerNodes = innerNodes;
            this.leafNodes = leafNodes;
            this.minPackedValue = (byte[])minPackedValue.Clone();
            this.maxPackedValue = (byte[])maxPackedValue.Clone();
            // stack arrays that keep information at different levels
            int treeDepth = GetTreeDepth(numLeaves);
            splitDimValueStack = new byte[treeDepth][];
            splitValuesStack = new byte[treeDepth][];
            splitValuesStack[0] = new byte[config.PackedIndexBytesLength()];
            leafBlockFPStack = new long[treeDepth + 1];
            readNodeDataPositions = new int[treeDepth + 1];
            rightNodePositions = new int[treeDepth];
            splitDimsPos = new int[treeDepth];
            negativeDeltas = new bool[config.numIndexDims * treeDepth];
            // information about the unbalance of the tree so we can report the exact size below a node
            this.pointCount = pointCount;
            rightMostLeafNode = (1 << treeDepth - 1) - 1;
            int lastLeafNodePointCount = checked((int)(pointCount % config.maxPointsInLeafNode));
            this.lastLeafNodePointCount = lastLeafNodePointCount == 0 ? config.maxPointsInLeafNode : lastLeafNodePointCount;
            // scratch objects, reused between clones so NN search are not creating those objects
            // in every clone.
            this.scratchIterator = scratchIterator;
            this.commonPrefixLengths = commonPrefixLengths;
            this.scratchDataPackedValue = scratchDataPackedValue;
            this.scratchMinIndexPackedValue = scratchMinIndexPackedValue;
            this.scratchMaxIndexPackedValue = scratchMaxIndexPackedValue;
            this.docIdsWriter = scratchIterator.docIdsWriter;
        }

        public virtual Lucene.Index.PointValues.PointTree Clone()
        {
            BKDPointTree index = new BKDPointTree(innerNodes.Clone(), leafNodes.Clone(), config, leafNodeOffset, version, pointCount, nodeID, level, minPackedValue, maxPackedValue, scratchIterator, scratchDataPackedValue, scratchMinIndexPackedValue, scratchMaxIndexPackedValue, commonPrefixLengths, isTreeBalanced);
            index.leafBlockFPStack[index.level] = leafBlockFPStack[level];
            if (IsLeafNode() == false)
            {
                // copy node data
                index.rightNodePositions[index.level] = rightNodePositions[level];
                index.readNodeDataPositions[index.level] = readNodeDataPositions[level];
                index.splitValuesStack[index.level] = (byte[])splitValuesStack[level].Clone();
                Array.Copy(negativeDeltas, level * config.numIndexDims, index.negativeDeltas, level * config.numIndexDims, config.numIndexDims);
                index.splitDimsPos[level] = splitDimsPos[level];
            }

            return index;
        }

        public virtual byte[] GetMinPackedValue()
        {
            return minPackedValue;
        }

        public virtual byte[] GetMaxPackedValue()
        {
            return maxPackedValue;
        }

        public virtual bool MoveToChild()
        {
            if (IsLeafNode())
            {
                return false;
            }

            ResetNodeDataPosition();
            PushBoundsLeft();
            PushLeft();
            return true;
        }

        private void ResetNodeDataPosition()
        {
            // move position of the inner nodes index to visit the first child
            if (Asserts.Enabled && !(readNodeDataPositions[level] <= innerNodes.GetFilePointer()))
                throw new InvalidOperationException("readNodeDataPositions[level]<=innerNodes.GetFilePointer()");
            innerNodes.Seek(readNodeDataPositions[level]);
        }

        private void PushBoundsLeft()
        {
            int splitDimPos = splitDimsPos[level];
            if (splitDimValueStack[level] == null)
            {
                splitDimValueStack[level] = new byte[config.bytesPerDim];
            }

            // save the dimension we are going to change
            Array.Copy(maxPackedValue, splitDimPos, splitDimValueStack[level], 0, config.bytesPerDim);
            if (Asserts.Enabled && !(ArrayUtil.GetUnsignedComparator(config.bytesPerDim)(maxPackedValue, splitDimPos, splitValuesStack[level], splitDimPos) >= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + config.bytesPerDim + " splitDimPos=" + splitDimsPos[level] + " config.numIndexDims()=" + config.numIndexDims + " config.numDims()=" + config.numDims);
            // add the split dim value:
            Array.Copy(splitValuesStack[level], splitDimPos, maxPackedValue, splitDimPos, config.bytesPerDim);
        }

        private void PushLeft()
        {
            nodeID *= 2;
            level++;
            ReadNodeData(true);
        }

        private void PushBoundsRight()
        {
            int splitDimPos = splitDimsPos[level];
            // we should have already visited the left node
            if (Asserts.Enabled && !(splitDimValueStack[level] != null))
                throw new InvalidOperationException("splitDimValueStack[level]!=null");
            // save the dimension we are going to change
            Array.Copy(minPackedValue, splitDimPos, splitDimValueStack[level], 0, config.bytesPerDim);
            if (Asserts.Enabled && !(ArrayUtil.GetUnsignedComparator(config.bytesPerDim)(minPackedValue, splitDimPos, splitValuesStack[level], splitDimPos) <= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + config.bytesPerDim + " splitDimPos=" + splitDimsPos[level] + " config.numIndexDims()=" + config.numIndexDims + " config.numDims()=" + config.numDims);
            // add the split dim value:
            Array.Copy(splitValuesStack[level], splitDimPos, minPackedValue, splitDimPos, config.bytesPerDim);
        }

        private void PushRight()
        {
            int nodePosition = rightNodePositions[level];
            if (Asserts.Enabled && !(nodePosition >= innerNodes.GetFilePointer()))
                throw new InvalidOperationException("nodePosition = " + nodePosition + " < currentPosition=" + innerNodes.GetFilePointer());
            innerNodes.Seek(nodePosition);
            nodeID = 2 * nodeID + 1;
            level++;
            ReadNodeData(false);
        }

        public virtual bool MoveToSibling()
        {
            if (IsLeftNode() == false || IsRootNode())
            {
                return false;
            }

            Pop();
            PopBounds(maxPackedValue);
            PushBoundsRight();
            PushRight();
            if (Asserts.Enabled && !(NodeExists()))
                throw new InvalidOperationException("NodeExists()");
            return true;
        }

        private void Pop()
        {
            nodeID /= 2;
            level--;
        }

        private void PopBounds(byte[] packedValue)
        {
            // restore the split dimension
            Array.Copy(splitDimValueStack[level], 0, packedValue, splitDimsPos[level], config.bytesPerDim);
        }

        public virtual bool MoveToParent()
        {
            if (IsRootNode())
            {
                return false;
            }

            byte[] packedValue = IsLeftNode() ? maxPackedValue : minPackedValue;
            Pop();
            PopBounds(packedValue);
            return true;
        }

        private bool IsRootNode()
        {
            return nodeID == nodeRoot;
        }

        private bool IsLeftNode()
        {
            return (nodeID & 1) == 0;
        }

        private bool IsLeafNode()
        {
            return nodeID >= leafNodeOffset;
        }

        private bool NodeExists()
        {
            return nodeID - leafNodeOffset < leafNodeOffset;
        }

        /// <summary>
        /// Only valid after pushLeft or pushRight, not pop!
        /// </summary>
        private long GetLeafBlockFP()
        {
            if (Asserts.Enabled && !(IsLeafNode()))
                throw new InvalidOperationException("nodeID=" + nodeID + " is not a leaf");
            return leafBlockFPStack[level];
        }

        public virtual long Size()
        {
            int leftMostLeafNode = nodeID;
            while (leftMostLeafNode < leafNodeOffset)
            {
                leftMostLeafNode = leftMostLeafNode * 2;
            }

            int rightMostLeafNode = nodeID;
            while (rightMostLeafNode < leafNodeOffset)
            {
                rightMostLeafNode = rightMostLeafNode * 2 + 1;
            }

            int numLeaves;
            if (rightMostLeafNode >= leftMostLeafNode)
            {
                // both are on the same level
                numLeaves = rightMostLeafNode - leftMostLeafNode + 1;
            }
            else
            {
                // left is one level deeper than right
                numLeaves = rightMostLeafNode - leftMostLeafNode + 1 + leafNodeOffset;
            }

            if (Asserts.Enabled && !(numLeaves == GetNumLeavesSlow(nodeID)))
                throw new InvalidOperationException(numLeaves + " " + GetNumLeavesSlow(nodeID));
            if (isTreeBalanced)
            {
                // before lucene 8.6, trees might have been constructed as fully balanced trees.
                return SizeFromBalancedTree(leftMostLeafNode, rightMostLeafNode);
            }

            // size for an unbalanced tree.
            return rightMostLeafNode == this.rightMostLeafNode ? (long)((numLeaves - 1)) * config.maxPointsInLeafNode + lastLeafNodePointCount : (long)(numLeaves) * config.maxPointsInLeafNode;
        }

        private long SizeFromBalancedTree(int leftMostLeafNode, int rightMostLeafNode)
        {
            // number of points that need to be distributed between leaves, one per leaf
            int extraPoints = checked((int)(((long)(config.maxPointsInLeafNode) * this.leafNodeOffset) - pointCount));
            if (Asserts.Enabled && !(extraPoints < leafNodeOffset))
                throw new InvalidOperationException("point excess should be lower than leafNodeOffset");
            // offset where we stop adding one point to the leaves
            int nodeOffset = leafNodeOffset - extraPoints;
            long count = 0;
            for (int node = leftMostLeafNode; node <= rightMostLeafNode; node++)
            {
                // offsetPosition provides which extra point will be added to this node
                if (BalanceTreeNodePosition(0, leafNodeOffset, node - leafNodeOffset, 0, 0) < nodeOffset)
                {
                    count += config.maxPointsInLeafNode;
                }
                else
                {
                    count += config.maxPointsInLeafNode - 1;
                }
            }

            return count;
        }

        private int BalanceTreeNodePosition(int minNode, int maxNode, int node, int position, int level)
        {
            if (maxNode - minNode == 1)
            {
                return position;
            }

            int mid = (minNode + maxNode + 1) >>> 1;
            if (mid > node)
            {
                return BalanceTreeNodePosition(minNode, mid, node, position, level + 1);
            }
            else
            {
                return BalanceTreeNodePosition(mid, maxNode, node, position + (1 << level), level + 1);
            }
        }

        public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
            ResetNodeDataPosition();
            AddAll(visitor, false);
        }

        public virtual void AddAll(PointValues.IntersectVisitor visitor, bool grown)
        {
            if (grown == false)
            {
                long size = Size();
                if (size <= int.MaxValue)
                {
                    visitor.Grow((int)(size));
                    grown = true;
                }
            }

            if (IsLeafNode())
            {
                // Leaf node
                leafNodes.Seek(GetLeafBlockFP());
                // How many points are stored in this leaf cell:
                int count = leafNodes.ReadVInt();
                // No need to call grow(), it has been called up-front
                // Borrow scratchIterator.docIds as decoding buffer
                docIdsWriter.ReadInts(leafNodes, count, visitor, scratchIterator.docIDs);
            }
            else
            {
                PushLeft();
                AddAll(visitor, grown);
                Pop();
                PushRight();
                AddAll(visitor, grown);
                Pop();
            }
        }

        public virtual void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            ResetNodeDataPosition();
            VisitLeavesOneByOne(visitor);
        }

        private void VisitLeavesOneByOne(PointValues.IntersectVisitor visitor)
        {
            if (IsLeafNode())
            {
                // Leaf node
                VisitDocValues(visitor, GetLeafBlockFP());
            }
            else
            {
                PushLeft();
                VisitLeavesOneByOne(visitor);
                Pop();
                PushRight();
                VisitLeavesOneByOne(visitor);
                Pop();
            }
        }

        private void VisitDocValues(PointValues.IntersectVisitor visitor, long fp)
        {
            // Leaf node; scan and filter all points in this block:
            int count = ReadDocIDs(leafNodes, fp, scratchIterator);
            if (version >= BKDWriter.VERSION_LOW_CARDINALITY_LEAVES)
            {
                VisitDocValuesWithCardinality(commonPrefixLengths, scratchDataPackedValue, scratchMinIndexPackedValue, scratchMaxIndexPackedValue, leafNodes, scratchIterator, count, visitor);
            }
            else
            {
                VisitDocValuesNoCardinality(commonPrefixLengths, scratchDataPackedValue, scratchMinIndexPackedValue, scratchMaxIndexPackedValue, leafNodes, scratchIterator, count, visitor);
            }
        }

        private int ReadDocIDs(IndexInput @in, long blockFP, BKDReaderDocIDSetIterator iterator)
        {
            @in.Seek(blockFP);
            // How many points are stored in this leaf cell:
            int count = @in.ReadVInt();
            docIdsWriter.ReadInts(@in, count, iterator.docIDs);
            return count;
        }

        // for assertions
        private int GetNumLeavesSlow(int node)
        {
            if (node >= 2 * leafNodeOffset)
            {
                return 0;
            }
            else if (node >= leafNodeOffset)
            {
                return 1;
            }
            else
            {
                int leftCount = GetNumLeavesSlow(node * 2);
                int rightCount = GetNumLeavesSlow(node * 2 + 1);
                return leftCount + rightCount;
            }
        }

        private void ReadNodeData(bool isLeft)
        {
            leafBlockFPStack[level] = leafBlockFPStack[level - 1];
            if (isLeft == false)
            {
                // read leaf block FP delta
                leafBlockFPStack[level] += innerNodes.ReadVLong();
            }

            if (IsLeafNode() == false)
            {
                Array.Copy(negativeDeltas, (level - 1) * config.numIndexDims, negativeDeltas, level * config.numIndexDims, config.numIndexDims);
                negativeDeltas[level * config.numIndexDims + (splitDimsPos[level - 1] / config.bytesPerDim)] = isLeft;
                if (splitValuesStack[level] == null)
                {
                    splitValuesStack[level] = (byte[])splitValuesStack[level - 1].Clone();
                }
                else
                {
                    Array.Copy(splitValuesStack[level - 1], 0, splitValuesStack[level], 0, config.PackedIndexBytesLength());
                }

                // read split dim, prefix, firstDiffByteDelta encoded as int:
                int code = innerNodes.ReadVInt();
                int splitDim = code % config.numIndexDims;
                splitDimsPos[level] = splitDim * config.bytesPerDim;
                code /= config.numIndexDims;
                int prefix = code % (1 + config.bytesPerDim);
                int suffix = config.bytesPerDim - prefix;
                if (suffix > 0)
                {
                    int firstDiffByteDelta = code / (1 + config.bytesPerDim);
                    if (negativeDeltas[level * config.numIndexDims + splitDim])
                    {
                        firstDiffByteDelta = -firstDiffByteDelta;
                    }

                    int startPos = splitDimsPos[level] + prefix;
                    int oldByte = splitValuesStack[level][startPos] & 0xFF;
                    splitValuesStack[level][startPos] = (byte)((oldByte + firstDiffByteDelta));
                    innerNodes.ReadBytes(splitValuesStack[level], startPos + 1, suffix - 1);
                }
                else
                {
                }

                int leftNumBytes;
                if (nodeID * 2 < leafNodeOffset)
                {
                    leftNumBytes = innerNodes.ReadVInt();
                }
                else
                {
                    leftNumBytes = 0;
                }

                rightNodePositions[level] = checked((int)innerNodes.GetFilePointer()) + leftNumBytes;
                readNodeDataPositions[level] = checked((int)innerNodes.GetFilePointer());
            }
        }

        private int GetTreeDepth(int numLeaves)
        {
            // First +1 because all the non-leave nodes makes another power
            // of 2; e.g. to have a fully balanced tree with 4 leaves you
            // need a depth=3 tree:
            // Second +1 because MathUtil.log computes floor of the logarithm; e.g.
            // with 5 leaves you need a depth=4 tree:
            return MathUtil.Log(numLeaves, 2) + 2;
        }

        private void VisitDocValuesNoCardinality(int[] commonPrefixLengths, byte[] scratchDataPackedValue, byte[] scratchMinIndexPackedValue, byte[] scratchMaxIndexPackedValue, IndexInput @in, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor)
        {
            ReadCommonPrefixes(commonPrefixLengths, scratchDataPackedValue, @in);
            if (config.numIndexDims != 1 && version >= BKDWriter.VERSION_LEAF_STORES_BOUNDS)
            {
                byte[] minPackedValue = scratchMinIndexPackedValue;
                Array.Copy(scratchDataPackedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength());
                byte[] maxPackedValue = scratchMaxIndexPackedValue;
                // Copy common prefixes before reading adjusted box
                Array.Copy(minPackedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength());
                ReadMinMax(commonPrefixLengths, minPackedValue, maxPackedValue, @in);
                // The index gives us range of values for each dimension, but the actual range of values
                // might be much more narrow than what the index told us, so we double check the relation
                // here, which is cheap yet might help figure out that the block either entirely matches
                // or does not match at all. This is especially more likely in the case that there are
                // multiple dimensions that have correlation, ie. splitting on one dimension also
                // significantly changes the range of values in another dimension.
                PointValues.Relation r = visitor.Compare(minPackedValue, maxPackedValue);
                if (r == PointValues.Relation.CELL_OUTSIDE_QUERY)
                {
                    return;
                }

                visitor.Grow(count);
                if (r == PointValues.Relation.CELL_INSIDE_QUERY)
                {
                    scratchIntsRef.ints = scratchIterator.docIDs;
                    scratchIntsRef.length = count;
                    visitor.Visit(scratchIntsRef);
                    return;
                }
            }
            else
            {
                visitor.Grow(count);
            }

            int compressedDim = ReadCompressedDim(@in);
            if (compressedDim == -1)
            {
                VisitUniqueRawDocValues(scratchDataPackedValue, scratchIterator, count, visitor);
            }
            else
            {
                VisitCompressedDocValues(commonPrefixLengths, scratchDataPackedValue, @in, scratchIterator, count, visitor, compressedDim);
            }
        }

        private void VisitDocValuesWithCardinality(int[] commonPrefixLengths, byte[] scratchDataPackedValue, byte[] scratchMinIndexPackedValue, byte[] scratchMaxIndexPackedValue, IndexInput @in, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor)
        {
            ReadCommonPrefixes(commonPrefixLengths, scratchDataPackedValue, @in);
            int compressedDim = ReadCompressedDim(@in);
            if (compressedDim == -1)
            {
                // all values are the same
                visitor.Grow(count);
                VisitUniqueRawDocValues(scratchDataPackedValue, scratchIterator, count, visitor);
            }
            else
            {
                if (config.numIndexDims != 1)
                {
                    byte[] minPackedValue = scratchMinIndexPackedValue;
                    Array.Copy(scratchDataPackedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength());
                    byte[] maxPackedValue = scratchMaxIndexPackedValue;
                    // Copy common prefixes before reading adjusted box
                    Array.Copy(minPackedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength());
                    ReadMinMax(commonPrefixLengths, minPackedValue, maxPackedValue, @in);
                    // The index gives us range of values for each dimension, but the actual range of values
                    // might be much more narrow than what the index told us, so we double check the relation
                    // here, which is cheap yet might help figure out that the block either entirely matches
                    // or does not match at all. This is especially more likely in the case that there are
                    // multiple dimensions that have correlation, ie. splitting on one dimension also
                    // significantly changes the range of values in another dimension.
                    PointValues.Relation r = visitor.Compare(minPackedValue, maxPackedValue);
                    if (r == PointValues.Relation.CELL_OUTSIDE_QUERY)
                    {
                        return;
                    }

                    visitor.Grow(count);
                    if (r == PointValues.Relation.CELL_INSIDE_QUERY)
                    {
                        scratchIntsRef.ints = scratchIterator.docIDs;
                        scratchIntsRef.length = count;
                        visitor.Visit(scratchIntsRef);
                        return;
                    }
                }
                else
                {
                    visitor.Grow(count);
                }

                if (compressedDim == -2)
                {
                    // low cardinality values
                    VisitSparseRawDocValues(commonPrefixLengths, scratchDataPackedValue, @in, scratchIterator, count, visitor);
                }
                else
                {
                    // high cardinality
                    VisitCompressedDocValues(commonPrefixLengths, scratchDataPackedValue, @in, scratchIterator, count, visitor, compressedDim);
                }
            }
        }

        private void ReadMinMax(int[] commonPrefixLengths, byte[] minPackedValue, byte[] maxPackedValue, IndexInput @in)
        {
            for (int dim = 0; dim < config.numIndexDims; dim++)
            {
                int prefix = commonPrefixLengths[dim];
                @in.ReadBytes(minPackedValue, dim * config.bytesPerDim + prefix, config.bytesPerDim - prefix);
                @in.ReadBytes(maxPackedValue, dim * config.bytesPerDim + prefix, config.bytesPerDim - prefix);
            }
        }

        // read cardinality and point
        private void VisitSparseRawDocValues(int[] commonPrefixLengths, byte[] scratchPackedValue, IndexInput @in, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor)
        {
            int i;
            for (i = 0; i < count;)
            {
                int length = @in.ReadVInt();
                for (int dim = 0; dim < config.numDims; dim++)
                {
                    int prefix = commonPrefixLengths[dim];
                    @in.ReadBytes(scratchPackedValue, dim * config.bytesPerDim + prefix, config.bytesPerDim - prefix);
                }

                scratchIterator.Reset(i, length);
                visitor.Visit(scratchIterator, scratchPackedValue);
                i += length;
            }

            if (i != count)
            {
                throw new Lucene.Index.CorruptIndexException("Sub blocks do not add up to the expected count: " + count + " != " + i, @in);
            }
        }

        // point is under commonPrefix
        private void VisitUniqueRawDocValues(byte[] scratchPackedValue, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor)
        {
            scratchIterator.Reset(0, count);
            visitor.Visit(scratchIterator, scratchPackedValue);
        }

        private void VisitCompressedDocValues(int[] commonPrefixLengths, byte[] scratchPackedValue, IndexInput @in, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor, int compressedDim)
        {
            // the byte at `compressedByteOffset` is compressed using run-length compression,
            // other suffix bytes are stored verbatim
            int compressedByteOffset = compressedDim * config.bytesPerDim + commonPrefixLengths[compressedDim];
            commonPrefixLengths[compressedDim]++;
            int i;
            for (i = 0; i < count;)
            {
                scratchPackedValue[compressedByteOffset] = @in.ReadByte();
                int runLen = (int)(uint)(@in.ReadByte());
                for (int j = 0; j < runLen; ++j)
                {
                    for (int dim = 0; dim < config.numDims; dim++)
                    {
                        int prefix = commonPrefixLengths[dim];
                        @in.ReadBytes(scratchPackedValue, dim * config.bytesPerDim + prefix, config.bytesPerDim - prefix);
                    }

                    visitor.Visit(scratchIterator.docIDs[i + j], scratchPackedValue);
                }

                i += runLen;
            }

            if (i != count)
            {
                throw new Lucene.Index.CorruptIndexException("Sub blocks do not add up to the expected count: " + count + " != " + i, @in);
            }
        }

        private int ReadCompressedDim(IndexInput @in)
        {
            int compressedDim = @in.ReadByte();
            if ((((sbyte)compressedDim) < -2) || ((sbyte)compressedDim) >= config.numDims || (version < BKDWriter.VERSION_LOW_CARDINALITY_LEAVES && ((sbyte)compressedDim) == -2))
            {
                throw new Lucene.Index.CorruptIndexException("Got compressedDim=" + compressedDim, @in);
            }

            return (sbyte)compressedDim;
        }

        private void ReadCommonPrefixes(int[] commonPrefixLengths, byte[] scratchPackedValue, IndexInput @in)
        {
            for (int dim = 0; dim < config.numDims; dim++)
            {
                int prefix = @in.ReadVInt();
                commonPrefixLengths[dim] = prefix;
                if (prefix > 0)
                {
                    @in.ReadBytes(scratchPackedValue, dim * config.bytesPerDim, prefix);
                } // System.out.println("R: " + dim + " of " + numDims + " prefix=" + prefix);
            }
        }

        public override string ToString()
        {
            return "nodeID=" + nodeID;
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    public override byte[] GetMinPackedValue()
    {
        return (byte[])minPackedValue.Clone();
    }

    public override byte[] GetMaxPackedValue()
    {
        return (byte[])maxPackedValue.Clone();
    }

    public override int GetNumDimensions()
    {
        return config.numDims;
    }

    public override int GetNumIndexDimensions()
    {
        return config.numIndexDims;
    }

    public override int GetBytesPerDimension()
    {
        return config.bytesPerDim;
    }

    public override long Size()
    {
        return pointCount;
    }

    public override int GetDocCount()
    {
        return docCount;
    }

    /// <summary>
    /// Reusable {@link DocIdSetIterator} to handle low cardinality leaves.
    /// </summary>
    private class BKDReaderDocIDSetIterator : AbstractDocIdSetIterator
    {
        private int idx;
        private int length;
        private int offset;
        internal readonly int[] docIDs;
        internal readonly DocIdsWriter docIdsWriter;
        public BKDReaderDocIDSetIterator(int maxPointsInLeafNode, int version)
        {
            this.docIDs = new int[maxPointsInLeafNode];
            this.docIdsWriter = new DocIdsWriter(maxPointsInLeafNode, version);
        }

        internal void Reset(int offset, int length)
        {
            this.offset = offset;
            this.length = length;
            if (Asserts.Enabled && !(offset + length <= docIDs.Length))
                throw new InvalidOperationException("offset+length<=docIDs.length");
            this.doc = -1;
            this.idx = 0;
        }

        public override int NextDoc()
        {
            if (idx == length)
            {
                doc = DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                doc = docIDs[offset + idx];
                idx++;
            }

            return doc;
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return length;
        }
    }
}
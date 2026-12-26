using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Util.Bkd;

/// <summary>
/// Handles reading a block KD-tree in byte[] space previously written with <see cref="BKDWriter"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    /// Caller must pre-seek the provided <see cref="IndexInput"/> to the index location that <see cref="BKDWriter.Finish"/> returned. BKD tree is always stored off-heap.
    /// </summary>
    public BKDReader(IndexInput metaIn, IndexInput indexIn, IndexInput dataIn)
    {
        version = CodecUtil.CheckHeader(metaIn, BKDWriter.CodecName, BKDWriter.VersionStart, BKDWriter.VersionCurrent);
        int numDims = metaIn.ReadVInt();
        int numIndexDims;
        if (version >= BKDWriter.VersionSelectiveIndexing)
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
        byte[] minPackedValue = new byte[config.PackedIndexBytesLength];
        byte[] maxPackedValue = new byte[config.PackedIndexBytesLength];
        metaIn.ReadBytes(minPackedValue, 0, config.PackedIndexBytesLength);
        metaIn.ReadBytes(maxPackedValue, 0, config.PackedIndexBytesLength);
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(config.BytesPerDim);
        for (int dim = 0; dim < config.NumIndexDims; dim++)
        {
            if (comparator(minPackedValue, dim * config.BytesPerDim, maxPackedValue, dim * config.BytesPerDim) > 0)
            {
                throw new CorruptIndexException("minPackedValue " + new BytesRef(minPackedValue) + " is > maxPackedValue " + new BytesRef(maxPackedValue) + " for dim=" + dim, metaIn);
            }
        }

        this.minPackedValue = minPackedValue;
        if (Arrays.Equals(maxPackedValue, minPackedValue))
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
        if (version >= BKDWriter.VersionMetaFile)
        {
            minLeafBlockFP = metaIn.ReadLong();
            indexStartPointer = metaIn.ReadLong();
        }
        else
        {
            indexStartPointer = indexIn.FilePointer;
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
        if (version >= BKDWriter.VersionMetaFile)
        {
            // since lucene 8.6 all trees are unbalanced.
            return false;
        }

        if (config.NumDims > 1)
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
        int lastLeafNodePointCount = checked((int)(pointCount % config.MaxPointsInLeafNode));
        // navigate to last node
        PointValues.IPointTree pointTree = GetPointTree();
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
        pointTree.VisitDocIDs(new AnonymousIntersectVisitor(count));
        return count[0] != lastLeafNodePointCount;
    }

    private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
    {
        private int[] count;

        public AnonymousIntersectVisitor(int[] count)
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
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NoMoreDocs)
            {
                Visit(docID);
            }
        }

        public override void Visit(IntsRef @ref)
        {
            count[0] += @ref.Length;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            throw new InvalidOperationException();
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            throw new InvalidOperationException();
        }
    }

    public override PointValues.IPointTree GetPointTree()
    {
        return new BKDPointTree(indexIn.Slice("packedIndex", indexStartPointer, numIndexBytes), this.@in.Clone(), config, numLeaves, version, pointCount, minPackedValue, maxPackedValue, isTreeBalanced);
    }

    internal class BKDPointTree : PointValues.IPointTree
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
        // the node of each level whose data was read last, 0 for none:
        private readonly int[] nodesRead;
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
            if (Asserts.Enabled && !(scratchIntsRef.Offset == 0))
                throw new InvalidOperationException("scratchIntsRef.offset==0");
        }

        internal BKDPointTree(IndexInput innerNodes, IndexInput leafNodes, BKDConfig config, int numLeaves, int version, long pointCount, byte[] minPackedValue, byte[] maxPackedValue, bool isTreeBalanced) : this(innerNodes, leafNodes, config, numLeaves, version, pointCount, 1, 1, minPackedValue, maxPackedValue, new BKDReaderDocIDSetIterator(config.MaxPointsInLeafNode, version), new byte[config.PackedBytesLength], new byte[config.PackedIndexBytesLength], new byte[config.PackedIndexBytesLength], new int[config.NumDims], isTreeBalanced)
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
            splitValuesStack[0] = new byte[config.PackedIndexBytesLength];
            leafBlockFPStack = new long[treeDepth + 1];
            nodesRead = new int[treeDepth + 1];
            readNodeDataPositions = new int[treeDepth + 1];
            rightNodePositions = new int[treeDepth];
            splitDimsPos = new int[treeDepth];
            negativeDeltas = new bool[config.NumIndexDims * treeDepth];
            // information about the unbalance of the tree so we can report the exact size below a node
            this.pointCount = pointCount;
            rightMostLeafNode = (1 << treeDepth - 1) - 1;
            int lastLeafNodePointCount = checked((int)(pointCount % config.MaxPointsInLeafNode));
            this.lastLeafNodePointCount = lastLeafNodePointCount == 0 ? config.MaxPointsInLeafNode : lastLeafNodePointCount;
            // scratch objects, reused between clones so NN search are not creating those objects
            // in every clone.
            this.scratchIterator = scratchIterator;
            this.commonPrefixLengths = commonPrefixLengths;
            this.scratchDataPackedValue = scratchDataPackedValue;
            this.scratchMinIndexPackedValue = scratchMinIndexPackedValue;
            this.scratchMaxIndexPackedValue = scratchMaxIndexPackedValue;
            this.docIdsWriter = scratchIterator.docIdsWriter;
        }

        public virtual PointValues.IPointTree Clone()
        {
            BKDPointTree index = new BKDPointTree(innerNodes.Clone(), leafNodes.Clone(), config, leafNodeOffset, version, pointCount, nodeID, level, minPackedValue, maxPackedValue, scratchIterator, scratchDataPackedValue, scratchMinIndexPackedValue, scratchMaxIndexPackedValue, commonPrefixLengths, isTreeBalanced);
            index.leafBlockFPStack[index.level] = leafBlockFPStack[level];
            if (IsLeafNode == false)
            {
                // copy node data
                index.rightNodePositions[index.level] = rightNodePositions[level];
                index.readNodeDataPositions[index.level] = readNodeDataPositions[level];
                index.splitValuesStack[index.level] = (byte[])splitValuesStack[level].Clone();
                Array.Copy(negativeDeltas, level * config.NumIndexDims, index.negativeDeltas, level * config.NumIndexDims, config.NumIndexDims);
                index.splitDimsPos[level] = splitDimsPos[level];
            }

            return index;
        }

        public virtual byte[] MinPackedValue => minPackedValue;

        public virtual byte[] MaxPackedValue => maxPackedValue;

        public virtual bool MoveToChild()
        {
            if (IsLeafNode)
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
            if (Asserts.Enabled && !(readNodeDataPositions[level] <= innerNodes.FilePointer))
                throw new InvalidOperationException("readNodeDataPositions[level]<=innerNodes.GetFilePointer()");
            innerNodes.Seek(readNodeDataPositions[level]);
        }

        private void PushBoundsLeft()
        {
            int splitDimPos = splitDimsPos[level];
            if (splitDimValueStack[level] == null)
            {
                splitDimValueStack[level] = new byte[config.BytesPerDim];
            }

            // save the dimension we are going to change
            Array.Copy(maxPackedValue, splitDimPos, splitDimValueStack[level], 0, config.BytesPerDim);
            if (Asserts.Enabled && !(ArrayUtil.GetUnsignedComparator(config.BytesPerDim)(maxPackedValue, splitDimPos, splitValuesStack[level], splitDimPos) >= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + config.BytesPerDim + " splitDimPos=" + splitDimsPos[level] + " config.numIndexDims()=" + config.NumIndexDims + " config.numDims()=" + config.NumDims);
            // add the split dim value:
            Array.Copy(splitValuesStack[level], splitDimPos, maxPackedValue, splitDimPos, config.BytesPerDim);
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
            Array.Copy(minPackedValue, splitDimPos, splitDimValueStack[level], 0, config.BytesPerDim);
            if (Asserts.Enabled && !(ArrayUtil.GetUnsignedComparator(config.BytesPerDim)(minPackedValue, splitDimPos, splitValuesStack[level], splitDimPos) <= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + config.BytesPerDim + " splitDimPos=" + splitDimsPos[level] + " config.numIndexDims()=" + config.NumIndexDims + " config.numDims()=" + config.NumDims);
            // add the split dim value:
            Array.Copy(splitValuesStack[level], splitDimPos, minPackedValue, splitDimPos, config.BytesPerDim);
        }

        private void PushRight()
        {
            int nodePosition = rightNodePositions[level];
            if (Asserts.Enabled && !(nodePosition >= innerNodes.FilePointer))
                throw new InvalidOperationException("nodePosition = " + nodePosition + " < currentPosition=" + innerNodes.FilePointer);
            innerNodes.Seek(nodePosition);
            nodeID = 2 * nodeID + 1;
            level++;
            ReadNodeData(false);
        }

        public virtual bool MoveToSibling()
        {
            if (IsLeftNode == false || IsRootNode)
            {
                return false;
            }

            Pop();
            PopBounds(maxPackedValue);
            PushBoundsRight();
            PushRight();
            if (Asserts.Enabled && !NodeExists())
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
            Array.Copy(splitDimValueStack[level], 0, packedValue, splitDimsPos[level], config.BytesPerDim);
        }

        public virtual bool MoveToParent()
        {
            if (IsRootNode)
            {
                return false;
            }

            byte[] packedValue = IsLeftNode ? maxPackedValue : minPackedValue;
            Pop();
            PopBounds(packedValue);
            return true;
        }

        private bool IsRootNode => nodeID == nodeRoot;

        private bool IsLeftNode => (nodeID & 1) == 0;

        private bool IsLeafNode => nodeID >= leafNodeOffset;

        private bool NodeExists()
        {
            return nodeID - leafNodeOffset < leafNodeOffset;
        }

        /// <summary>
        /// Only valid after pushLeft or pushRight, not pop!
        /// </summary>
        private long LeafBlockFP
        {
            get
            {
                if (Asserts.Enabled && !IsLeafNode)
                    throw new InvalidOperationException("nodeID=" + nodeID + " is not a leaf");
                return leafBlockFPStack[level];
            }
        }

        internal bool IsOfOneDimension => config.NumDims == 1 && config.NumIndexDims == 1;

        /// <summary>
        /// What <see cref="PointValues.EstimatePointCount(PointValues.IntersectVisitor)"/> says for a range in one dimension. Where the general way goes to
        /// both children of a node and compares the bounds of each, the value that divides them is enough here: only a child in which the range begins or
        /// ends is read.
        /// </summary>
        internal long EstimatePointCount(ReadOnlySpan<byte> lower, ReadOnlySpan<byte> upper, long upperBound)
        {
            ReadOnlySpan<byte> min = minPackedValue.AsSpan(0, config.BytesPerDim), max = maxPackedValue.AsSpan(0, config.BytesPerDim);
            if (min.SequenceCompareTo(upper) > 0 || max.SequenceCompareTo(lower) < 0)
            {
                return 0L;
            }

            return EstimatePointCount(lower, upper, lower.SequenceCompareTo(min) <= 0, max.SequenceCompareTo(upper) <= 0, upperBound);
        }

        private long EstimatePointCount(ReadOnlySpan<byte> lower, ReadOnlySpan<byte> upper, bool fromStart, bool toEnd, long upperBound)
        {
            if (fromStart && toEnd)
            {
                return Count;
            }

            if (IsLeafNode)
            {
                // Assume half the points matched
                return (Count + 1) / 2;
            }

            ReadOnlySpan<byte> split = splitValuesStack[level].AsSpan(0, config.BytesPerDim);
            bool left = lower.SequenceCompareTo(split) <= 0, right = split.SequenceCompareTo(upper) <= 0;
            int node = nodeID;
            long cost = 0;
            level++;
            if (left)
            {
                nodeID = 2 * node;
                if (!(fromStart && right || IsLeafNode))
                {
                    ReadNodeData(true, readNodeDataPositions[level - 1]);
                }

                cost = EstimatePointCount(lower, upper, fromStart, right, upperBound);
            }

            if (right && cost < upperBound)
            {
                nodeID = 2 * node + 1;
                if (!(left && toEnd || IsLeafNode))
                {
                    ReadNodeData(false, rightNodePositions[level - 1]);
                }

                cost += EstimatePointCount(lower, upper, left, toEnd, upperBound - cost);
            }

            level--;
            nodeID = node;
            return cost;
        }

        /// <summary>
        /// Does nothing if this node was the last one read in its level. Who sorts by a number asks again and again for ranges of which one end moves a little.
        /// </summary>
        private void ReadNodeData(bool isLeft, int position)
        {
            if (nodesRead[level] != nodeID)
            {
                innerNodes.Seek(position);
                ReadNodeData(isLeft);
            }
        }

        public virtual long Count
        {
            get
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
                return rightMostLeafNode == this.rightMostLeafNode ? (long)(numLeaves - 1) * config.MaxPointsInLeafNode + lastLeafNodePointCount : (long)numLeaves * config.MaxPointsInLeafNode;
            }
        }

        private long SizeFromBalancedTree(int leftMostLeafNode, int rightMostLeafNode)
        {
            // number of points that need to be distributed between leaves, one per leaf
            int extraPoints = checked((int)(((long)config.MaxPointsInLeafNode * this.leafNodeOffset) - pointCount));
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
                    count += config.MaxPointsInLeafNode;
                }
                else
                {
                    count += config.MaxPointsInLeafNode - 1;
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
                long size = Count;
                if (size <= int.MaxValue)
                {
                    visitor.Grow((int)size);
                    grown = true;
                }
            }

            if (IsLeafNode)
            {
                // Leaf node
                leafNodes.Seek(LeafBlockFP);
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
            if (IsLeafNode)
            {
                // Leaf node
                VisitDocValues(visitor, LeafBlockFP);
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
            if (version >= BKDWriter.VersionLowCardinalityLeaves)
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
            nodesRead[level] = nodeID;
            leafBlockFPStack[level] = leafBlockFPStack[level - 1];
            if (isLeft == false)
            {
                // read leaf block FP delta
                leafBlockFPStack[level] += innerNodes.ReadVLong();
            }

            if (IsLeafNode == false)
            {
                Array.Copy(negativeDeltas, (level - 1) * config.NumIndexDims, negativeDeltas, level * config.NumIndexDims, config.NumIndexDims);
                negativeDeltas[level * config.NumIndexDims + (splitDimsPos[level - 1] / config.BytesPerDim)] = isLeft;
                if (splitValuesStack[level] == null)
                {
                    splitValuesStack[level] = (byte[])splitValuesStack[level - 1].Clone();
                }
                else
                {
                    Array.Copy(splitValuesStack[level - 1], 0, splitValuesStack[level], 0, config.PackedIndexBytesLength);
                }

                // read split dim, prefix, firstDiffByteDelta encoded as int:
                int code = innerNodes.ReadVInt();
                int splitDim = code % config.NumIndexDims;
                splitDimsPos[level] = splitDim * config.BytesPerDim;
                code /= config.NumIndexDims;
                int prefix = code % (1 + config.BytesPerDim);
                int suffix = config.BytesPerDim - prefix;
                if (suffix > 0)
                {
                    int firstDiffByteDelta = code / (1 + config.BytesPerDim);
                    if (negativeDeltas[level * config.NumIndexDims + splitDim])
                    {
                        firstDiffByteDelta = -firstDiffByteDelta;
                    }

                    int startPos = splitDimsPos[level] + prefix;
                    int oldByte = splitValuesStack[level][startPos] & 0xFF;
                    splitValuesStack[level][startPos] = (byte)(oldByte + firstDiffByteDelta);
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

                rightNodePositions[level] = checked((int)innerNodes.FilePointer) + leftNumBytes;
                readNodeDataPositions[level] = checked((int)innerNodes.FilePointer);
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
            if (config.NumIndexDims != 1 && version >= BKDWriter.VersionLeafStoresBounds)
            {
                byte[] minPackedValue = scratchMinIndexPackedValue;
                Array.Copy(scratchDataPackedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength);
                byte[] maxPackedValue = scratchMaxIndexPackedValue;
                // Copy common prefixes before reading adjusted box
                Array.Copy(minPackedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength);
                ReadMinMax(commonPrefixLengths, minPackedValue, maxPackedValue, @in);
                // The index gives us range of values for each dimension, but the actual range of values
                // might be much more narrow than what the index told us, so we double check the relation
                // here, which is cheap yet might help figure out that the block either entirely matches
                // or does not match at all. This is especially more likely in the case that there are
                // multiple dimensions that have correlation, ie. splitting on one dimension also
                // significantly changes the range of values in another dimension.
                PointValues.Relation r = visitor.Compare(minPackedValue, maxPackedValue);
                if (r == PointValues.Relation.CellOutsideQuery)
                {
                    return;
                }

                visitor.Grow(count);
                if (r == PointValues.Relation.CellInsideQuery)
                {
                    scratchIntsRef.Ints = scratchIterator.docIDs;
                    scratchIntsRef.Length = count;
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
            if (compressedDim != -1 && config.NumDims == 1 && visitor.IsRange(out byte[] lower, out byte[] upper, out bool outside))
            {
                visitor.Grow(count);
                (int from, int to) = FindRange(scratchDataPackedValue.AsSpan(0, config.BytesPerDim), commonPrefixLengths[0], @in, count, compressedDim == -2, lower, upper);
                if (outside)
                {
                    VisitDocs(visitor, 0, from);
                    VisitDocs(visitor, to, count);
                }
                else
                {
                    VisitDocs(visitor, from, to);
                }

                return;
            }

            if (compressedDim == -1)
            {
                // all values are the same
                visitor.Grow(count);
                VisitUniqueRawDocValues(scratchDataPackedValue, scratchIterator, count, visitor);
            }
            else
            {
                if (config.NumIndexDims != 1)
                {
                    byte[] minPackedValue = scratchMinIndexPackedValue;
                    Array.Copy(scratchDataPackedValue, 0, minPackedValue, 0, config.PackedIndexBytesLength);
                    byte[] maxPackedValue = scratchMaxIndexPackedValue;
                    // Copy common prefixes before reading adjusted box
                    Array.Copy(minPackedValue, 0, maxPackedValue, 0, config.PackedIndexBytesLength);
                    ReadMinMax(commonPrefixLengths, minPackedValue, maxPackedValue, @in);
                    // The index gives us range of values for each dimension, but the actual range of values
                    // might be much more narrow than what the index told us, so we double check the relation
                    // here, which is cheap yet might help figure out that the block either entirely matches
                    // or does not match at all. This is especially more likely in the case that there are
                    // multiple dimensions that have correlation, ie. splitting on one dimension also
                    // significantly changes the range of values in another dimension.
                    PointValues.Relation r = visitor.Compare(minPackedValue, maxPackedValue);
                    if (r == PointValues.Relation.CellOutsideQuery)
                    {
                        return;
                    }

                    visitor.Grow(count);
                    if (r == PointValues.Relation.CellInsideQuery)
                    {
                        scratchIntsRef.Ints = scratchIterator.docIDs;
                        scratchIntsRef.Length = count;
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

        private void VisitDocs(PointValues.IntersectVisitor visitor, int from, int to)
        {
            if (from < to)
            {
                scratchIntsRef.Ints = scratchIterator.docIDs;
                scratchIntsRef.Offset = from;
                scratchIntsRef.Length = to - from;
                visitor.Visit(scratchIntsRef);
                scratchIntsRef.Offset = 0;
            }
        }

        private byte[] scratchRun = [];

        /// <summary>
        /// Which of the values of a leaf lie in a range, of which both ends belong to it. They are in order, so this looks for the ends. Java reads each
        /// value and compares it with both bounds.
        /// </summary>
        /// <param name="value">what all of them begin with, and room for the rest</param>
        private (int From, int To) FindRange(Span<byte> value, int prefix, IndexInput @in, int count, bool lowCardinality, ReadOnlySpan<byte> lower, ReadOnlySpan<byte> upper)
        {
            int from = 0, to = 0;
            for (int i = 0, length; i < count; i += length)
            {
                // Either one value that many documents have, or a run of values that begin with the same byte
                int known = prefix, values = 1;
                if (lowCardinality)
                {
                    length = @in.ReadVInt();
                }
                else
                {
                    value[known++] = @in.ReadByte();
                    values = length = @in.ReadByte();
                }

                if (length <= 0 || length > count - i)
                {
                    throw new CorruptIndexException("Sub blocks do not add up to the expected count: " + count + " != " + (i + length), @in);
                }

                int rest = value.Length - known;
                if (scratchRun.Length < values * rest)
                {
                    scratchRun = new byte[ArrayUtil.Oversize(values * rest, 1)];
                }

                @in.ReadBytes(scratchRun, 0, values * rest);
                ReadOnlySpan<byte> begin = value.Slice(0, known), run = scratchRun.AsSpan(0, values * rest);
                int below = CountBelow(begin, run, values, lower, false), upTo = CountBelow(begin, run, values, upper, true);
                from += values == length ? below : below * length;
                to += values == length ? upTo : upTo * length;
                if (upTo < values)
                {
                    break;
                }
            }

            return (from, Math.Max(from, to));
        }

        /// <summary>
        /// How many values of a run are less than the bound, or equal to it if that counts too.
        /// </summary>
        private static int CountBelow(ReadOnlySpan<byte> begin, ReadOnlySpan<byte> run, int values, ReadOnlySpan<byte> bound, bool orEqual)
        {
            int order = begin.SequenceCompareTo(bound.Slice(0, begin.Length));
            if (order != 0)
            {
                return order < 0 ? values : 0;
            }

            bound = bound.Slice(begin.Length);
            int low = 0, high = values;
            while (low < high)
            {
                int mid = (low + high) >>> 1;
                order = run.Slice(mid * bound.Length, bound.Length).SequenceCompareTo(bound);
                if (order < 0 || orEqual && order == 0)
                {
                    low = mid + 1;
                }
                else
                {
                    high = mid;
                }
            }

            return low;
        }

        private void ReadMinMax(int[] commonPrefixLengths, byte[] minPackedValue, byte[] maxPackedValue, IndexInput @in)
        {
            for (int dim = 0; dim < config.NumIndexDims; dim++)
            {
                int prefix = commonPrefixLengths[dim];
                @in.ReadBytes(minPackedValue, dim * config.BytesPerDim + prefix, config.BytesPerDim - prefix);
                @in.ReadBytes(maxPackedValue, dim * config.BytesPerDim + prefix, config.BytesPerDim - prefix);
            }
        }

        // read cardinality and point
        private void VisitSparseRawDocValues(int[] commonPrefixLengths, byte[] scratchPackedValue, IndexInput @in, BKDReaderDocIDSetIterator scratchIterator, int count, PointValues.IntersectVisitor visitor)
        {
            int i;
            for (i = 0; i < count;)
            {
                int length = @in.ReadVInt();
                for (int dim = 0; dim < config.NumDims; dim++)
                {
                    int prefix = commonPrefixLengths[dim];
                    @in.ReadBytes(scratchPackedValue, dim * config.BytesPerDim + prefix, config.BytesPerDim - prefix);
                }

                scratchIterator.Reset(i, length);
                visitor.Visit(scratchIterator, scratchPackedValue);
                i += length;
            }

            if (i != count)
            {
                throw new CorruptIndexException("Sub blocks do not add up to the expected count: " + count + " != " + i, @in);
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
            int compressedByteOffset = compressedDim * config.BytesPerDim + commonPrefixLengths[compressedDim];
            commonPrefixLengths[compressedDim]++;
            int i;
            for (i = 0; i < count;)
            {
                scratchPackedValue[compressedByteOffset] = @in.ReadByte();
                int runLen = (int)(uint)@in.ReadByte();
                for (int j = 0; j < runLen; ++j)
                {
                    for (int dim = 0; dim < config.NumDims; dim++)
                    {
                        int prefix = commonPrefixLengths[dim];
                        @in.ReadBytes(scratchPackedValue, dim * config.BytesPerDim + prefix, config.BytesPerDim - prefix);
                    }

                    visitor.Visit(scratchIterator.docIDs[i + j], scratchPackedValue);
                }

                i += runLen;
            }

            if (i != count)
            {
                throw new CorruptIndexException("Sub blocks do not add up to the expected count: " + count + " != " + i, @in);
            }
        }

        private int ReadCompressedDim(IndexInput @in)
        {
            int compressedDim = @in.ReadByte();
            if ((((sbyte)compressedDim) < -2) || ((sbyte)compressedDim) >= config.NumDims || (version < BKDWriter.VersionLowCardinalityLeaves && ((sbyte)compressedDim) == -2))
            {
                throw new CorruptIndexException("Got compressedDim=" + compressedDim, @in);
            }

            return (sbyte)compressedDim;
        }

        private void ReadCommonPrefixes(int[] commonPrefixLengths, byte[] scratchPackedValue, IndexInput @in)
        {
            for (int dim = 0; dim < config.NumDims; dim++)
            {
                int prefix = @in.ReadVInt();
                commonPrefixLengths[dim] = prefix;
                if (prefix > 0)
                {
                    @in.ReadBytes(scratchPackedValue, dim * config.BytesPerDim, prefix);
                } // System.out.println("R: " + dim + " of " + numDims + " prefix=" + prefix);
            }
        }

        public override string ToString()
        {
            return "nodeID=" + nodeID;
        }

        object ICloneable.Clone()
        {
            return Clone();
        }
    }

    public override byte[] MinPackedValue => (byte[])minPackedValue.Clone();

    public override byte[] MaxPackedValue => (byte[])maxPackedValue.Clone();

    public override int NumDimensions => config.NumDims;

    public override int NumIndexDimensions => config.NumIndexDims;

    public override int BytesPerDimension => config.BytesPerDim;

    public override long Count => pointCount;

    public override int DocCount => docCount;

    /// <summary>
    /// Reusable <see cref="DocIdSetIterator"/> to handle low cardinality leaves.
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
                doc = DocIdSetIterator.NoMoreDocs;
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

        public override long Cost => length;
    }
}

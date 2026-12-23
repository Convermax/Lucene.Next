using static Lucene.Codecs.Simpletext.SimpleTextPointsWriter;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Bkd;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
internal sealed class SimpleTextBKDReader : PointValues
{
    // Packed array of byte[] holding all split values in the full binary tree:
    private readonly byte[] splitPackedValues;
    internal readonly long[] leafBlockFPs;
    private readonly int leafNodeOffset;
    internal readonly BKDConfig config;
    internal readonly int bytesPerIndexEntry;
    internal readonly IndexInput @in;
    internal readonly byte[] minPackedValue;
    internal readonly byte[] maxPackedValue;
    internal readonly long pointCount;
    internal readonly int docCount;
    internal readonly int version;
    public SimpleTextBKDReader(IndexInput @in, int numDims, int numIndexDims, int maxPointsInLeafNode, int bytesPerDim, long[] leafBlockFPs, byte[] splitPackedValues, byte[] minPackedValue, byte[] maxPackedValue, long pointCount, int docCount)
    {
        this.@in = @in;
        this.config = new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
        // no version check here because callers of this API (SimpleText) have no back compat:
        bytesPerIndexEntry = numIndexDims == 1 ? bytesPerDim : bytesPerDim + 1;
        this.leafNodeOffset = leafBlockFPs.Length;
        this.leafBlockFPs = leafBlockFPs;
        this.splitPackedValues = splitPackedValues;
        this.minPackedValue = minPackedValue;
        this.maxPackedValue = maxPackedValue;
        this.pointCount = pointCount;
        this.docCount = docCount;
        this.version = SimpleTextBKDWriter.VERSION_CURRENT;
        if (Asserts.Enabled && !(minPackedValue.Length == config.PackedIndexBytesLength()))
            throw new InvalidOperationException("minPackedValue.length==config.PackedIndexBytesLength()");
        if (Asserts.Enabled && !(maxPackedValue.Length == config.PackedIndexBytesLength()))
            throw new InvalidOperationException("maxPackedValue.length==config.PackedIndexBytesLength()");
    }

    public override Lucene.Index.PointValues.PointTree GetPointTree()
    {
        return new SimpleTextPointTree(this, @in.Clone(), 1, 1, minPackedValue, maxPackedValue);
    }

    private class SimpleTextPointTree : Lucene.Index.PointValues.PointTree
    {
        internal readonly int[] scratchDocIDs;
        internal readonly byte[] scratchPackedValue;
        internal int nodeID;
        internal int level;
        internal readonly int rootNode;
        // holds the min / max value of the current node.
        private readonly byte[] minPackedValue, maxPackedValue;
        // holds the previous value of the split dimension
        private readonly byte[][] splitDimValueStack;
        // holds the splitDim for each level:
        private readonly int[] splitDims;
        private readonly IndexInput @in;
        internal SimpleTextPointTree(SimpleTextBKDReader pclass,IndexInput @in, int nodeID, int level, byte[] minPackedValue, byte[] maxPackedValue)
        {
            this.@in = @in;
            this.pclass = pclass;
            this.scratchDocIDs = new int[this.pclass.config.maxPointsInLeafNode];
            this.scratchPackedValue = new byte[this.pclass.config.PackedBytesLength()];
            this.nodeID = nodeID;
            this.rootNode = nodeID;
            this.level = level;
            this.maxPackedValue = (byte[])maxPackedValue.Clone();
            this.minPackedValue = (byte[])minPackedValue.Clone();
            int treeDepth = GetTreeDepth(this.pclass.leafNodeOffset);
            splitDimValueStack = new byte[treeDepth + 1][];
            splitDims = new int[treeDepth + 1];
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

        public virtual Lucene.Index.PointValues.PointTree Clone()
        {
            SimpleTextPointTree index = new SimpleTextPointTree(this.pclass, @in.Clone(), nodeID, level, minPackedValue, maxPackedValue);
            if (IsLeafNode() == false)
            {
                // copy node data
                index.splitDims[level] = splitDims[level];
                index.splitDimValueStack[level] = splitDimValueStack[level];
            }

            return index;
        }

        public virtual bool MoveToChild()
        {
            if (IsLeafNode())
            {
                return false;
            }

            PushLeft();
            return true;
        }

        private void PushLeft()
        {
            int address = nodeID * this.pclass.bytesPerIndexEntry;
            // final int splitDimPos;
            if (this.pclass.config.numIndexDims == 1)
            {
                splitDims[level] = 0;
            }
            else
            {
                splitDims[level] = (this.pclass.splitPackedValues[address++] & 0xff);
            }

            int splitDimPos = splitDims[level] * this.pclass.config.bytesPerDim;
            if (splitDimValueStack[level] == null)
            {
                splitDimValueStack[level] = new byte[this.pclass.config.bytesPerDim];
            }

            // save the dimension we are going to change
            Array.Copy(maxPackedValue, splitDimPos, splitDimValueStack[level], 0, this.pclass.config.bytesPerDim);
            if (Asserts.Enabled && !(DummyArrays.CompareUnsigned(maxPackedValue, splitDimPos, splitDimPos + this.pclass.config.bytesPerDim, this.pclass.splitPackedValues, address, address + this.pclass.config.bytesPerDim) >= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + this.pclass.config.bytesPerDim + " splitDim=" + splitDims[level] + " config.numIndexDims()=" + this.pclass.config.numIndexDims + " config.numDims=" + this.pclass.config.numDims);
            nodeID *= 2;
            level++;
            // add the split dim value:
            Array.Copy(this.pclass.splitPackedValues, address, maxPackedValue, splitDimPos, this.pclass.config.bytesPerDim);
        }

        public virtual bool MoveToSibling()
        {
            if (nodeID != rootNode && (nodeID & 1) == 0)
            {
                Pop(true);
                PushRight();
                return true;
            }

            return false;
        }

        private void PushRight()
        {
            int address = nodeID * this.pclass.bytesPerIndexEntry;
            if (this.pclass.config.numIndexDims == 1)
            {
                splitDims[level] = 0;
            }
            else
            {
                splitDims[level] = (this.pclass.splitPackedValues[address++] & 0xff);
            }

            int splitDimPos = splitDims[level] * this.pclass.config.bytesPerDim;
            // we should have already visit the left node
            if (Asserts.Enabled && !(splitDimValueStack[level] != null))
                throw new InvalidOperationException("splitDimValueStack[level]!=null");
            // save the dimension we are going to change
            Array.Copy(minPackedValue, splitDimPos, splitDimValueStack[level], 0, this.pclass.config.bytesPerDim);
            if (Asserts.Enabled && !(DummyArrays.CompareUnsigned(minPackedValue, splitDimPos, splitDimPos + this.pclass.config.bytesPerDim, this.pclass.splitPackedValues, address, address + this.pclass.config.bytesPerDim) <= 0))
                throw new InvalidOperationException("config.bytesPerDim()=" + this.pclass.config.bytesPerDim + " splitDim=" + splitDims[level] + " config.numIndexDims()=" + this.pclass.config.numIndexDims + " config.numDims=" + this.pclass.config.numDims);
            nodeID = 2 * nodeID + 1;
            level++;
            // add the split dim value:
            Array.Copy(this.pclass.splitPackedValues, address, minPackedValue, splitDimPos, this.pclass.config.bytesPerDim);
        }

        public virtual bool MoveToParent()
        {
            if (nodeID == rootNode)
            {
                return false;
            }

            Pop((nodeID & 1) == 0);
            return true;
        }

        private void Pop(bool isLeft)
        {
            nodeID /= 2;
            level--;
            // restore the split dimension
            if (isLeft)
            {
                Array.Copy(splitDimValueStack[level], 0, maxPackedValue, splitDims[level] * this.pclass.config.bytesPerDim, this.pclass.config.bytesPerDim);
            }
            else
            {
                Array.Copy(splitDimValueStack[level], 0, minPackedValue, splitDims[level] * this.pclass.config.bytesPerDim, this.pclass.config.bytesPerDim);
            }
        }

        public virtual byte[] GetMinPackedValue()
        {
            return (byte[])minPackedValue.Clone();
        }

        public virtual byte[] GetMaxPackedValue()
        {
            return (byte[])maxPackedValue.Clone();
        }

        public virtual long Size()
        {
            int leftMostLeafNode = nodeID;
            while (leftMostLeafNode < this.pclass.leafNodeOffset)
            {
                leftMostLeafNode = leftMostLeafNode * 2;
            }

            int rightMostLeafNode = nodeID;
            while (rightMostLeafNode < this.pclass.leafNodeOffset)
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
                numLeaves = rightMostLeafNode - leftMostLeafNode + 1 + this.pclass.leafNodeOffset;
            }

            if (Asserts.Enabled && !(numLeaves == GetNumLeavesSlow(nodeID)))
                throw new InvalidOperationException(numLeaves + " " + GetNumLeavesSlow(nodeID));
            return SizeFromBalancedTree(leftMostLeafNode, rightMostLeafNode);
        }

        private long SizeFromBalancedTree(int leftMostLeafNode, int rightMostLeafNode)
        {
            // number of points that need to be distributed between leaves, one per leaf
            int extraPoints = checked((int)(((long)(this.pclass.config.maxPointsInLeafNode) * this.pclass.leafNodeOffset) - this.pclass.pointCount));
            if (Asserts.Enabled && !(extraPoints < this.pclass.leafNodeOffset))
                throw new InvalidOperationException("point excess should be lower than leafNodeOffset");
            // offset where we stop adding one point to the leaves
            int nodeOffset = this.pclass.leafNodeOffset - extraPoints;
            long count = 0;
            for (int node = leftMostLeafNode; node <= rightMostLeafNode; node++)
            {
                // offsetPosition provides which extra point will be added to this node
                if (BalanceTreeNodePosition(0, this.pclass.leafNodeOffset, node - this.pclass.leafNodeOffset, 0, 0) < nodeOffset)
                {
                    count += this.pclass.config.maxPointsInLeafNode;
                }
                else
                {
                    count += this.pclass.config.maxPointsInLeafNode - 1;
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

        private int GetNumLeavesSlow(int node)
        {
            if (node >= 2 * this.pclass.leafNodeOffset)
            {
                return 0;
            }
            else if (node >= this.pclass.leafNodeOffset)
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

        public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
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
                BytesRefBuilder scratch = new BytesRefBuilder();
                @in.Seek(this.pclass.leafBlockFPs[nodeID - this.pclass.leafNodeOffset]);
                ReadLine(@in, scratch);
                int count = ParseInt(scratch, BLOCK_COUNT);
                for (int i = 0; i < count; i++)
                {
                    ReadLine(@in, scratch);
                    visitor.Visit(ParseInt(scratch, BLOCK_DOC_ID));
                }
            }
            else
            {
                PushLeft();
                AddAll(visitor, grown);
                Pop(true);
                PushRight();
                AddAll(visitor, grown);
                Pop(false);
            }
        }

        public virtual void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            if (IsLeafNode())
            {
                // Leaf node
                int leafID = nodeID - this.pclass.leafNodeOffset;
                // Leaf node; scan and filter all points in this block:
                int count = ReadDocIDs(@in, this.pclass.leafBlockFPs[leafID], scratchDocIDs);
                // Again, this time reading values and checking with the visitor
                visitor.Grow(count);
                // NOTE: we don't do prefix coding, so we ignore commonPrefixLengths
                if (Asserts.Enabled && !(scratchPackedValue.Length == this.pclass.config.PackedBytesLength()))
                    throw new InvalidOperationException("scratchPackedValue.length==config.PackedBytesLength()");
                BytesRefBuilder scratch = new BytesRefBuilder();
                for (int i = 0; i < count; i++)
                {
                    ReadLine(@in, scratch);
                    if (Asserts.Enabled && !(StartsWith(scratch, BLOCK_VALUE)))
                        throw new InvalidOperationException("StartsWith(scratch,BLOCK_VALUE)");
                    BytesRef br = SimpleTextUtil.FromBytesRefString(StripPrefix(scratch, BLOCK_VALUE));
                    if (Asserts.Enabled && !(br.length == this.pclass.config.PackedBytesLength()))
                        throw new InvalidOperationException("br.length==config.PackedBytesLength()");
                    Array.Copy(br.bytes, br.offset, scratchPackedValue, 0, this.pclass.config.PackedBytesLength());
                    visitor.Visit(scratchDocIDs[i], scratchPackedValue);
                }
            }
            else
            {
                PushLeft();
                VisitDocValues(visitor);
                Pop(true);
                PushRight();
                VisitDocValues(visitor);
                Pop(false);
            }
        }

        internal virtual int ReadDocIDs(IndexInput @in, long blockFP, int[] docIDs)
        {
            BytesRefBuilder scratch = new BytesRefBuilder();
            @in.Seek(blockFP);
            ReadLine(@in, scratch);
            int count = ParseInt(scratch, BLOCK_COUNT);
            for (int i = 0; i < count; i++)
            {
                ReadLine(@in, scratch);
                docIDs[i] = ParseInt(scratch, BLOCK_DOC_ID);
            }

            return count;
        }

        public virtual bool IsLeafNode()
        {
            return nodeID >= this.pclass.leafNodeOffset;
        }

        private int ParseInt(BytesRefBuilder scratch, BytesRef prefix)
        {
            if (Asserts.Enabled && !(StartsWith(scratch, prefix)))
                throw new InvalidOperationException("StartsWith(scratch,prefix)");
            return int.Parse(StripPrefix(scratch, prefix), CultureInfo.InvariantCulture);
        }

        private string StripPrefix(BytesRefBuilder scratch, BytesRef prefix)
        {
            return Encoding.UTF8.GetString(scratch.Bytes(), prefix.length, scratch.Length() - prefix.length);
        }

        private bool StartsWith(BytesRefBuilder scratch, BytesRef prefix)
        {
            return StringHelper.StartsWith(scratch.Get(), prefix);
        }

        private void ReadLine(IndexInput @in, BytesRefBuilder scratch)
        {
            SimpleTextUtil.ReadLine(@in, scratch);
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }

        private readonly SimpleTextBKDReader pclass;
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
}
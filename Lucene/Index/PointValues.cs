using Lucene.Document;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Util.ArrayUtil;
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

namespace Lucene.Index;
public abstract class PointValues
{
    /// <summary>
    /// Maximum number of bytes for each dimension
    /// </summary>
    public static readonly int MAX_NUM_BYTES = 16;
    /// <summary>
    /// Maximum number of dimensions
    /// </summary>
    public static readonly int MAX_DIMENSIONS = BKDConfig.MAX_DIMS;
    /// <summary>
    /// Maximum number of index dimensions
    /// </summary>
    public static readonly int MAX_INDEX_DIMENSIONS = BKDConfig.MAX_INDEX_DIMS;
    /// <summary>
    /// Return the cumulated number of points across all leaves of the given {@link IndexReader}.
    /// Leaves that do not have points for the given field are ignored.
    /// </summary>
    /// <remarks>@seePointValues#size()</remarks>
    public static long Size(IndexReader reader, string field)
    {
        long size = 0;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PointValues values = ctx.Reader().GetPointValues(field);
            if (values != null)
            {
                size += values.Size();
            }
        }

        return size;
    }

    /// <summary>
    /// Return the cumulated number of docs that have points across all leaves of the given {@link
    /// IndexReader}. Leaves that do not have points for the given field are ignored.
    /// </summary>
    /// <remarks>@seePointValues#getDocCount()</remarks>
    public static int GetDocCount(IndexReader reader, string field)
    {
        int count = 0;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PointValues values = ctx.Reader().GetPointValues(field);
            if (values != null)
            {
                count += values.GetDocCount();
            }
        }

        return count;
    }

    /// <summary>
    /// Return the minimum packed values across all leaves of the given {@link IndexReader}. Leaves
    /// that do not have points for the given field are ignored.
    /// </summary>
    /// <remarks>@seePointValues#getMinPackedValue()</remarks>
    public static byte[] GetMinPackedValue(IndexReader reader, string field)
    {
        byte[] minValue = null;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PointValues values = ctx.Reader().GetPointValues(field);
            if (values == null)
            {
                continue;
            }

            byte[] leafMinValue = values.GetMinPackedValue();
            if (leafMinValue == null)
            {
                continue;
            }

            if (minValue == null)
            {
                minValue = (byte[])leafMinValue.Clone();
            }
            else
            {
                int numDimensions = values.GetNumIndexDimensions();
                int numBytesPerDimension = values.GetBytesPerDimension();
                Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
                for (int i = 0; i < numDimensions; ++i)
                {
                    int offset = i * numBytesPerDimension;
                    if (comparator(leafMinValue, offset, minValue, offset) < 0)
                    {
                        Array.Copy(leafMinValue, offset, minValue, offset, numBytesPerDimension);
                    }
                }
            }
        }

        return minValue;
    }

    /// <summary>
    /// Return the maximum packed values across all leaves of the given {@link IndexReader}. Leaves
    /// that do not have points for the given field are ignored.
    /// </summary>
    /// <remarks>@seePointValues#getMaxPackedValue()</remarks>
    public static byte[] GetMaxPackedValue(IndexReader reader, string field)
    {
        byte[] maxValue = null;
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PointValues values = ctx.Reader().GetPointValues(field);
            if (values == null)
            {
                continue;
            }

            byte[] leafMaxValue = values.GetMaxPackedValue();
            if (leafMaxValue == null)
            {
                continue;
            }

            if (maxValue == null)
            {
                maxValue = (byte[])leafMaxValue.Clone();
            }
            else
            {
                int numDimensions = values.GetNumIndexDimensions();
                int numBytesPerDimension = values.GetBytesPerDimension();
                Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
                for (int i = 0; i < numDimensions; ++i)
                {
                    int offset = i * numBytesPerDimension;
                    if (comparator(leafMaxValue, offset, maxValue, offset) > 0)
                    {
                        Array.Copy(leafMaxValue, offset, maxValue, offset, numBytesPerDimension);
                    }
                }
            }
        }

        return maxValue;
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    protected PointValues()
    {
    }

    /// <summary>
    /// Used by {@link #intersect} to check how each recursive cell corresponds to the query.
    /// </summary>
    public enum Relation
    {
        /// <summary>
        /// Return this if the cell is fully contained by the query
        /// </summary>
        CELL_INSIDE_QUERY,
        /// <summary>
        /// Return this if the cell and query do not overlap
        /// </summary>
        CELL_OUTSIDE_QUERY,
        /// <summary>
        /// Return this if the cell partially overlaps the query
        /// </summary>
        CELL_CROSSES_QUERY
    }

    /// <summary>
    /// Create a new {@link PointTree} to navigate the index
    /// </summary>
    public abstract Lucene.Index.PointValues.PointTree GetPointTree();
    /// <summary>
    /// Basic operations to read the KD-tree.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface PointTree : ICloneable
    {
        /// <summary>
        /// Clone, the current node becomes the root of the new tree.
        /// </summary>
        Lucene.Index.PointValues.PointTree Clone();
        /// <summary>
        /// Move to the first child node and return {@code true} upon success. Returns {@code false} for
        /// leaf nodes and {@code true} otherwise.
        /// </summary>
        bool MoveToChild();
        /// <summary>
        /// Move to the next sibling node and return {@code true} upon success. Returns {@code false} if
        /// the current node has no more siblings.
        /// </summary>
        bool MoveToSibling();
        /// <summary>
        /// Move to the parent node and return {@code true} upon success. Returns {@code false} for the
        /// root node and {@code true} otherwise.
        /// </summary>
        bool MoveToParent();
        /// <summary>
        /// Return the minimum packed value of the current node.
        /// </summary>
        byte[] GetMinPackedValue();
        /// <summary>
        /// Return the maximum packed value of the current node.
        /// </summary>
        byte[] GetMaxPackedValue();
        /// <summary>
        /// Return the number of points below the current node.
        /// </summary>
        long Size();
        /// <summary>
        /// Visit all the docs below the current node.
        /// </summary>
        void VisitDocIDs(Lucene.Index.PointValues.IntersectVisitor visitor);
        /// <summary>
        /// Visit all the docs and values below the current node.
        /// </summary>
        void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor);
    }

    /// <summary>
    /// We recurse the {@link PointTree}, using a provided instance of this to guide the recursion.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract class IntersectVisitor
    {
        /// <summary>
        /// Called for all documents in a leaf cell that's fully contained by the query. The consumer
        /// should blindly accept the docID.
        /// </summary>
        public abstract void Visit(int docID);
        /// <summary>
        /// Similar to {@link IntersectVisitor#visit(int)}, but a bulk visit and implementations may have
        /// their optimizations.
        /// 
        /// <p>It is guaranteed that the given iterator is not positioned;
        /// </summary>
        public virtual void Visit(DocIdSetIterator iterator)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                Visit(docID);
            }
        }

        /// <summary>
        /// Similar to {@link IntersectVisitor#visit(int)}, but a bulk visit and implements may have
        /// their optimizations. Even if the implementation does the same thing this method, this may be
        /// a speed improvement due to fewer virtual calls.
        /// </summary>
        public virtual void Visit(IntsRef @ref)
        {
            for (int i = @ref.offset; i < @ref.length + @ref.offset; i++)
            {
                Visit(@ref.ints[i]);
            }
        }

        /// <summary>
        /// Called for all documents in a leaf cell that crosses the query. The consumer should
        /// scrutinize the packedValue to decide whether to accept it. In the 1D case, values are visited
        /// in increasing order, and in the case of ties, in increasing docID order. Wrappers that
        /// combine or remap other readers, such as {@link SortingCodecReader}, do not preserve this
        /// order, so consumers that read from arbitrary {@link CodecReader}s, such as merges, must not
        /// rely on it.
        /// </summary>
        public abstract void Visit(int docID, byte[] packedValue);
        /// <summary>
        /// Similar to {@link IntersectVisitor#visit(int, byte[])} but in this case the packedValue can
        /// have more than one docID associated to it. The provided iterator should not escape the scope
        /// of this method so that implementations of PointValues are free to reuse it,
        /// </summary>
        public virtual void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            DefaultVisit(iterator, packedValue);
        }
        public void DefaultVisit(DocIdSetIterator iterator, byte[] packedValue)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                Visit(docID, packedValue);
            }
        }

        /// <summary>
        /// Called for non-leaf cells to test how the cell relates to the query, to determine how to
        /// further recurse down the tree.
        /// </summary>
        public abstract Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue);
        /// <summary>
        /// Notifies the caller that this many documents are about to be visited
        /// </summary>
        public virtual void Grow(int count)
        {
        }
    }

    /// <summary>
    /// Finds all documents and points matching the provided visitor. This method does not enforce live
    /// documents, so it's up to the caller to test whether each document is deleted, if necessary.
    /// </summary>
    public void Intersect(Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        Lucene.Index.PointValues.PointTree pointTree = GetPointTree();
        Intersect(visitor, pointTree);
        if (Asserts.Enabled && !(pointTree.MoveToParent() == false))
            throw new InvalidOperationException("pointTree.MoveToParent()==false");
    }

    private static void Intersect(Lucene.Index.PointValues.IntersectVisitor visitor, Lucene.Index.PointValues.PointTree pointTree)
    {
        while (true)
        {
            Lucene.Index.PointValues.Relation compare = visitor.Compare(pointTree.GetMinPackedValue(), pointTree.GetMaxPackedValue());
            if (compare == Relation.CELL_INSIDE_QUERY)
            {
                // This cell is fully inside the query shape: recursively add all points in this cell
                // without filtering
                pointTree.VisitDocIDs(visitor);
            }
            else if (compare == Relation.CELL_CROSSES_QUERY)
            {
                // The cell crosses the shape boundary, or the cell fully contains the query, so we fall
                // through and do full filtering:
                if (pointTree.MoveToChild())
                {
                    continue;
                }

                // TODO: we can assert that the first value here in fact matches what the pointTree
                // claimed?
                // Leaf node; scan and filter all points in this block:
                pointTree.VisitDocValues(visitor);
            }

            while (pointTree.MoveToSibling() == false)
            {
                if (pointTree.MoveToParent() == false)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Estimate the number of points that would be visited by {@link #intersect} with the given {@link
    /// IntersectVisitor}. This should run many times faster than {@link #intersect(IntersectVisitor)}.
    /// </summary>
    public long EstimatePointCount(Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        try
        {
            Lucene.Index.PointValues.PointTree pointTree = GetPointTree();
            long count = EstimatePointCount(visitor, pointTree, long.MaxValue);
            if (Asserts.Enabled && !(pointTree.MoveToParent() == false))
                throw new InvalidOperationException("pointTree.MoveToParent()==false");
            return count;
        }
        catch (System.IO.IOException ioe)
        {
            throw new System.IO.IOException(nameof(IOException), ioe);
        }
    }

    /// <summary>
    /// Estimate if the point count that would be matched by {@link #intersect} with the given {@link
    /// IntersectVisitor} is greater than or equal to the upperBound.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static bool IsEstimatedPointCountGreaterThanOrEqualTo(Lucene.Index.PointValues.IntersectVisitor visitor, Lucene.Index.PointValues.PointTree pointTree, long upperBound)
    {
        return EstimatePointCount(visitor, pointTree, upperBound) >= upperBound;
    }

    /// <summary>
    /// Estimate the number of documents that would be matched by {@link #intersect} with the given
    /// {@link IntersectVisitor}. The estimation will terminate when the point count gets greater than
    /// or equal to the upper bound.
    /// 
    /// <p>TODO: will broad-first help estimation terminate earlier?
    /// </summary>
    private static long EstimatePointCount(Lucene.Index.PointValues.IntersectVisitor visitor, Lucene.Index.PointValues.PointTree pointTree, long upperBound)
    {
        Lucene.Index.PointValues.Relation r = visitor.Compare(pointTree.GetMinPackedValue(), pointTree.GetMaxPackedValue());
        switch (r)
        {
            case Relation.CELL_OUTSIDE_QUERY:
                // This cell is fully outside the query shape: no points added
                return 0L;
            case Relation.CELL_INSIDE_QUERY:
                // This cell is fully inside the query shape: add all points
                return pointTree.Size();
            case Relation.CELL_CROSSES_QUERY:
                // The cell crosses the shape boundary: keep recursing
                if (pointTree.MoveToChild())
                {
                    long cost = 0;
                    do
                    {
                        cost += EstimatePointCount(visitor, pointTree, upperBound - cost);
                    }
                    while (cost < upperBound && pointTree.MoveToSibling());
                    pointTree.MoveToParent();
                    return cost;
                }
                else
                {
                    // Assume half the points matched
                    return (pointTree.Size() + 1) / 2;
                }

            default:
                throw new ArgumentException("Unreachable code");
                break;
        }
    }

    /// <summary>
    /// Estimate the number of documents that would be matched by {@link #intersect} with the given
    /// {@link IntersectVisitor}. This should run many times faster than {@link
    /// #intersect(IntersectVisitor)}.
    /// </summary>
    /// <remarks>@seeDocIdSetIterator#cost</remarks>
    public long EstimateDocCount(Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        long estimatedPointCount = EstimatePointCount(visitor);
        int docCount = GetDocCount();
        double size = Size();
        if (estimatedPointCount >= size)
        {
            // math all docs
            return docCount;
        }
        else if (size == docCount || estimatedPointCount == 0L)
        {
            // if the point count estimate is 0 or we have only single values
            // return this estimate
            return estimatedPointCount;
        }
        else
        {
            // in case of multi values estimate the number of docs using the solution provided in
            // https://math.stackexchange.com/questions/1175295/urn-problem-probability-of-drawing-balls-of-k-unique-colors
            // then approximate the solution for points per doc << size() which results in the expression
            // D * (1 - ((N - n) / N)^(N/D))
            // where D is the total number of docs, N the total number of points and n the estimated point
            // count
            long docEstimate = (long)((docCount * (1D - Math.Pow((size - estimatedPointCount) / size, size / docCount))));
            return docEstimate == 0L ? 1L : docEstimate;
        }
    }

    /// <summary>
    /// Returns minimum value for each dimension, packed, or null if {@link #size} is <code>0</code>
    /// </summary>
    public abstract byte[] GetMinPackedValue();
    /// <summary>
    /// Returns maximum value for each dimension, packed, or null if {@link #size} is <code>0</code>
    /// </summary>
    public abstract byte[] GetMaxPackedValue();
    /// <summary>
    /// Returns how many dimensions are represented in the values
    /// </summary>
    public abstract int GetNumDimensions();
    /// <summary>
    /// Returns how many dimensions are used for the index
    /// </summary>
    public abstract int GetNumIndexDimensions();
    /// <summary>
    /// Returns the number of bytes per dimension
    /// </summary>
    public abstract int GetBytesPerDimension();
    /// <summary>
    /// Returns the total number of indexed points across all documents.
    /// </summary>
    public abstract long Size();
    /// <summary>
    /// Returns the total number of documents that have indexed at least one point.
    /// </summary>
    public abstract int GetDocCount();
}

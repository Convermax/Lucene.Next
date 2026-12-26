using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Bkd;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Access to indexed numeric values.
/// </para>
/// <para>
/// Points represent numeric values and are indexed differently than ordinary text. Instead of an
/// inverted index, points are indexed with datastructures such as <see href="https://en.wikipedia.org/wiki/K-d_tree">KD-trees</see>. These structures are optimized for
/// operations such as <i>range</i>, <i>distance</i>, <i>nearest-neighbor</i>, and
/// <i>point-in-polygon</i> queries.
///
/// <para><b>Basic Point Types</b></para>
///
/// <para><b>Basic point types in Java and Lucene</b></para>
/// </para>
/// <list type="table">
/// <listheader>
/// <term>Java type</term>
/// <description>Lucene class</description>
/// </listheader>
/// <item>
/// <term><c>int</c></term>
/// <description><see cref="Lucene.Documents.IntPoint"/></description>
/// </item>
/// <item>
/// <term><c>long</c></term>
/// <description><see cref="Lucene.Documents.LongPoint"/></description>
/// </item>
/// <item>
/// <term><c>float</c></term>
/// <description><see cref="Lucene.Documents.FloatPoint"/></description>
/// </item>
/// <item>
/// <term><c>double</c></term>
/// <description><see cref="Lucene.Documents.DoublePoint"/></description>
/// </item>
/// <item>
/// <term><c>byte[]</c></term>
/// <description><see cref="Lucene.Documents.BinaryPoint"/></description>
/// </item>
/// <item>
/// <term><c>InetAddress</c></term>
/// <description><see cref="Lucene.Documents.InetAddressPoint"/></description>
/// </item>
/// <item>
/// <term><c>BigInteger</c></term>
/// <description>BigIntegerPoint*</description>
/// </item>
/// </list>
/// <para>
/// * in the <i>lucene-sandbox</i> jar<br/>
/// </para>
/// <para>
/// Basic Lucene point types behave like their java peers: for example <see cref="Lucene.Documents.IntPoint"/> represents
/// a signed 32-bit <see cref="int"/>, supporting values ranging from <c>int.MinValue</c> to
/// <c>int.MaxValue</c>, ordered consistent with <c>int.CompareTo(int)</c>. In
/// addition to indexing support, point classes also contain static methods (such as <see cref="Lucene.Documents.IntPoint.NewRangeQuery(string, int, int)"/>) for creating common queries. For example:
/// </para>
/// <code>
///   // add year 1970 to document
///   document.add(new IntPoint("year", 1970));
///   // index document
///   writer.addDocument(document);
///   ...
///   // issue range query of 1960-1980
///   Query query = IntPoint.newRangeQuery("year", 1960, 1980);
///   TopDocs docs = searcher.search(query, ...);
/// </code>
/// <para>
/// <para><b>Geospatial Point Types</b></para>
///
/// Although basic point types such as <see cref="Lucene.Documents.DoublePoint"/> support points in multi-dimensional space
/// too, Lucene has specialized classes for location data. These classes are optimized for location
/// data: they are more space-efficient and support special operations such as <i>distance</i> and
/// <i>polygon</i> queries. There are currently two implementations: <br/>
/// </para>
/// <list type="number">
/// <item><description><see cref="Lucene.Documents.LatLonPoint"/>: indexes <c>(latitude,longitude)</c> as <c>(x,y)</c> in
///       two-dimensional space.</description></item>
/// <item><description>Geo3DPoint*
///       in <i>lucene-spatial3d</i>: indexes <c>(latitude,longitude)</c> as <c>(x,y,z)</c> in
///       three-dimensional space.</description></item>
/// </list>
/// <para>
/// * does <b>not</b> support altitude, 3D here means "uses three dimensions under-the-hood"<br/>
///
/// <para><b>Advanced usage</b></para>
///
/// Custom structures can be created on top of single- or multi- dimensional basic types, on top of
/// <see cref="Lucene.Documents.BinaryPoint"/> for more flexibility, or via custom <see cref="Lucene.Documents.Field"/> subclasses.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class PointValues
{
    /// <summary>
    /// Maximum number of bytes for each dimension
    /// </summary>
    public static readonly int MaxNumBytes = 16;
    /// <summary>
    /// Maximum number of dimensions
    /// </summary>
    public static readonly int MaxDimensions = BKDConfig.MaxDims;
    /// <summary>
    /// Maximum number of index dimensions
    /// </summary>
    public static readonly int MaxIndexDimensions = BKDConfig.MaxIndexDims;
    /// <summary>
    /// Return the cumulated number of points across all leaves of the given <see cref="IndexReader"/>.
    /// Leaves that do not have points for the given field are ignored.
    /// </summary>
    /// <seealso cref="PointValues.Count"/>
    public static long GetSize(IndexReader reader, string field)
    {
        long size = 0;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            PointValues values = ctx.Reader.GetPointValues(field);
            if (values != null)
            {
                size += values.Count;
            }
        }

        return size;
    }

    /// <summary>
    /// Return the cumulated number of docs that have points across all leaves of the given <see cref="IndexReader"/>. Leaves that do not have points for the given field are ignored.
    /// </summary>
    /// <seealso cref="PointValues.DocCount"/>
    public static int GetDocCount(IndexReader reader, string field)
    {
        int count = 0;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            PointValues values = ctx.Reader.GetPointValues(field);
            if (values != null)
            {
                count += values.DocCount;
            }
        }

        return count;
    }

    /// <summary>
    /// Return the minimum packed values across all leaves of the given <see cref="IndexReader"/>. Leaves
    /// that do not have points for the given field are ignored.
    /// </summary>
    /// <seealso cref="PointValues.MinPackedValue"/>
    public static byte[] GetMinPackedValue(IndexReader reader, string field)
    {
        byte[] minValue = null;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            PointValues values = ctx.Reader.GetPointValues(field);
            if (values == null)
            {
                continue;
            }

            byte[] leafMinValue = values.MinPackedValue;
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
                int numDimensions = values.NumIndexDimensions;
                int numBytesPerDimension = values.BytesPerDimension;
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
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
    /// Return the maximum packed values across all leaves of the given <see cref="IndexReader"/>. Leaves
    /// that do not have points for the given field are ignored.
    /// </summary>
    /// <seealso cref="PointValues.MaxPackedValue"/>
    public static byte[] GetMaxPackedValue(IndexReader reader, string field)
    {
        byte[] maxValue = null;
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            PointValues values = ctx.Reader.GetPointValues(field);
            if (values == null)
            {
                continue;
            }

            byte[] leafMaxValue = values.MaxPackedValue;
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
                int numDimensions = values.NumIndexDimensions;
                int numBytesPerDimension = values.BytesPerDimension;
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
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
    /// Used by <see cref="Intersect(PointValues.IntersectVisitor)"/> to check how each recursive cell corresponds to the query.
    /// </summary>
    public enum Relation
    {
        /// <summary>
        /// Return this if the cell is fully contained by the query
        /// </summary>
        CellInsideQuery,
        /// <summary>
        /// Return this if the cell and query do not overlap
        /// </summary>
        CellOutsideQuery,
        /// <summary>
        /// Return this if the cell partially overlaps the query
        /// </summary>
        CellCrossesQuery
    }

    /// <summary>
    /// Create a new <see cref="IPointTree"/> to navigate the index
    /// </summary>
    public abstract PointValues.IPointTree GetPointTree();
    /// <summary>
    /// Basic operations to read the KD-tree.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public interface IPointTree : ICloneable
    {
        /// <summary>
        /// Clone, the current node becomes the root of the new tree.
        /// </summary>
        new PointValues.IPointTree Clone();
        /// <summary>
        /// Move to the first child node and return <c>true</c> upon success. Returns <c>false</c> for
        /// leaf nodes and <c>true</c> otherwise.
        /// </summary>
        bool MoveToChild();
        /// <summary>
        /// Move to the next sibling node and return <c>true</c> upon success. Returns <c>false</c> if
        /// the current node has no more siblings.
        /// </summary>
        bool MoveToSibling();
        /// <summary>
        /// Move to the parent node and return <c>true</c> upon success. Returns <c>false</c> for the
        /// root node and <c>true</c> otherwise.
        /// </summary>
        bool MoveToParent();
        /// <summary>
        /// Return the minimum packed value of the current node.
        /// </summary>
        byte[] MinPackedValue { get; }
        /// <summary>
        /// Return the maximum packed value of the current node.
        /// </summary>
        byte[] MaxPackedValue { get; }
        /// <summary>
        /// Return the number of points below the current node.
        /// </summary>
        long Count { get; }
        /// <summary>
        /// Visit all the docs below the current node.
        /// </summary>
        void VisitDocIDs(PointValues.IntersectVisitor visitor);
        /// <summary>
        /// Visit all the docs and values below the current node.
        /// </summary>
        void VisitDocValues(PointValues.IntersectVisitor visitor);
    }

    /// <summary>
    /// We recurse the <see cref="IPointTree"/>, using a provided instance of this to guide the recursion.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract class IntersectVisitor
    {
        /// <summary>
        /// Called for all documents in a leaf cell that's fully contained by the query. The consumer
        /// should blindly accept the docID.
        /// </summary>
        public abstract void Visit(int docID);
        /// <summary>
        /// <para>
        /// Similar to <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(int)"/>, but a bulk visit and implementations may have
        /// their optimizations.
        /// </para>
        /// <para>
        /// It is guaranteed that the given iterator is not positioned;
        /// </para>
        /// </summary>
        public virtual void Visit(DocIdSetIterator iterator)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NoMoreDocs)
            {
                Visit(docID);
            }
        }

        /// <summary>
        /// Similar to <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(int)"/>, but a bulk visit and implements may have
        /// their optimizations. Even if the implementation does the same thing this method, this may be
        /// a speed improvement due to fewer virtual calls.
        /// </summary>
        public virtual void Visit(IntsRef @ref)
        {
            for (int i = @ref.Offset; i < @ref.Length + @ref.Offset; i++)
            {
                Visit(@ref.Ints[i]);
            }
        }

        /// <summary>
        /// Called for all documents in a leaf cell that crosses the query. The consumer should
        /// scrutinize the packedValue to decide whether to accept it. In the 1D case, values are visited
        /// in increasing order, and in the case of ties, in increasing docID order. Wrappers that
        /// combine or remap other readers, such as <see cref="SortingCodecReader"/>, do not preserve this
        /// order, so consumers that read from arbitrary <see cref="CodecReader"/>s, such as merges, must not
        /// rely on it.
        /// </summary>
        public abstract void Visit(int docID, byte[] packedValue);
        /// <summary>
        /// Similar to <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(int, byte[])"/> but in this case the packedValue can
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
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NoMoreDocs)
            {
                Visit(docID, packedValue);
            }
        }

        /// <summary>
        /// Called for non-leaf cells to test how the cell relates to the query, to determine how to
        /// further recurse down the tree.
        /// </summary>
        public abstract PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue);
        /// <summary>
        /// Whether this only wants the documents whose value of a single dimension lies between two bounds, or is one of them. Then a reader that has the
        /// values in order looks for the bounds instead of asking for each value.
        /// </summary>
        /// <param name="outside">whether it wants the others instead</param>
        internal virtual bool IsRange(out byte[] lower, out byte[] upper, out bool outside)
        {
            lower = upper = null;
            return outside = false;
        }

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
    public void Intersect(PointValues.IntersectVisitor visitor)
    {
        PointValues.IPointTree pointTree = GetPointTree();
        Intersect(visitor, pointTree);
        if (Asserts.Enabled && !(pointTree.MoveToParent() == false))
            throw new InvalidOperationException("pointTree.MoveToParent()==false");
    }

    private static void Intersect(PointValues.IntersectVisitor visitor, PointValues.IPointTree pointTree)
    {
        while (true)
        {
            PointValues.Relation compare = visitor.Compare(pointTree.MinPackedValue, pointTree.MaxPackedValue);
            if (compare == Relation.CellInsideQuery)
            {
                // This cell is fully inside the query shape: recursively add all points in this cell
                // without filtering
                pointTree.VisitDocIDs(visitor);
            }
            else if (compare == Relation.CellCrossesQuery)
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
    /// Estimate the number of points that would be visited by <see cref="Intersect(PointValues.IntersectVisitor)"/> with the given <see cref="IntersectVisitor"/>. This should run many times faster than <see cref="Intersect(PointValues.IntersectVisitor)"/>.
    /// </summary>
    public long EstimatePointCount(PointValues.IntersectVisitor visitor)
    {
        try
        {
            PointValues.IPointTree pointTree = GetPointTree();
            long count = Estimate(visitor, pointTree, long.MaxValue);
            if (Asserts.Enabled && !(pointTree.MoveToParent() == false))
                throw new InvalidOperationException("pointTree.MoveToParent()==false");
            return count;
        }
        catch (IOException ioe)
        {
            throw new IOException(nameof(IOException), ioe);
        }
    }

    /// <summary>
    /// Estimate if the point count that would be matched by <see cref="Intersect(PointValues.IntersectVisitor)"/> with the given <see cref="IntersectVisitor"/> is greater than or equal to the upperBound.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static bool IsEstimatedPointCountGreaterThanOrEqualTo(PointValues.IntersectVisitor visitor, PointValues.IPointTree pointTree, long upperBound)
    {
        return Estimate(visitor, pointTree, upperBound) >= upperBound;
    }

    private static long Estimate(PointValues.IntersectVisitor visitor, PointValues.IPointTree pointTree, long upperBound)
    {
        if (pointTree is BKDReader.BKDPointTree { IsOfOneDimension: true } tree && visitor.IsRange(out byte[] lower, out byte[] upper, out bool outside) && !outside)
        {
            return tree.EstimatePointCount(lower, upper, upperBound);
        }

        return EstimatePointCount(visitor, pointTree, upperBound);
    }

    /// <summary>
    /// <para>
    /// Estimate the number of documents that would be matched by <see cref="Intersect(PointValues.IntersectVisitor)"/> with the given
    /// <see cref="IntersectVisitor"/>. The estimation will terminate when the point count gets greater than
    /// or equal to the upper bound.
    /// </para>
    /// <para>
    /// TODO: will broad-first help estimation terminate earlier?
    /// </para>
    /// </summary>
    private static long EstimatePointCount(PointValues.IntersectVisitor visitor, PointValues.IPointTree pointTree, long upperBound)
    {
        PointValues.Relation r = visitor.Compare(pointTree.MinPackedValue, pointTree.MaxPackedValue);
        switch (r)
        {
            case Relation.CellOutsideQuery:
                // This cell is fully outside the query shape: no points added
                return 0L;
            case Relation.CellInsideQuery:
                // This cell is fully inside the query shape: add all points
                return pointTree.Count;
            case Relation.CellCrossesQuery:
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
                    return (pointTree.Count + 1) / 2;
                }

            default:
                throw new ArgumentException("Unreachable code");
        }
    }

    /// <summary>
    /// Estimate the number of documents that would be matched by <see cref="Intersect(PointValues.IntersectVisitor)"/> with the given
    /// <see cref="IntersectVisitor"/>. This should run many times faster than <see cref="Intersect(PointValues.IntersectVisitor)"/>.
    /// </summary>
    /// <remarks>See <c>DocIdSetIterator.Cost</c></remarks>
    public long EstimateDocCount(PointValues.IntersectVisitor visitor)
    {
        long estimatedPointCount = EstimatePointCount(visitor);
        int docCount = DocCount;
        double size = Count;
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
            long docEstimate = (long)(docCount * (1D - Math.Pow((size - estimatedPointCount) / size, size / docCount)));
            return docEstimate == 0L ? 1L : docEstimate;
        }
    }

    /// <summary>
    /// Returns minimum value for each dimension, packed, or null if <see cref="Count"/> is <c>0</c>
    /// </summary>
    public abstract byte[] MinPackedValue { get; }
    /// <summary>
    /// Returns maximum value for each dimension, packed, or null if <see cref="Count"/> is <c>0</c>
    /// </summary>
    public abstract byte[] MaxPackedValue { get; }
    /// <summary>
    /// Returns how many dimensions are represented in the values
    /// </summary>
    public abstract int NumDimensions { get; }
    /// <summary>
    /// Returns how many dimensions are used for the index
    /// </summary>
    public abstract int NumIndexDimensions { get; }
    /// <summary>
    /// Returns the number of bytes per dimension
    /// </summary>
    public abstract int BytesPerDimension { get; }
    /// <summary>
    /// Returns the total number of indexed points across all documents.
    /// </summary>
    public abstract long Count { get; }
    /// <summary>
    /// Returns the total number of documents that have indexed at least one point.
    /// </summary>
    public abstract int DocCount { get; }
}

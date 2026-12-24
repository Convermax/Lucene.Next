using System.Globalization;
using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Index.PointValues;
using static Lucene.Util.ArrayUtil;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A range query that can take advantage of the fact that the index is sorted to speed up execution.
/// If the index is sorted on the same field as the query, it performs binary search on the field's
/// numeric doc values to find the documents at the lower and upper ends of the range.
/// </para>
/// <para>
/// This optimized execution strategy is only used if the following conditions hold:
/// </para>
/// <list type="bullet">
/// <item><description>The index is sorted, and its primary sort is on the same field as the query.</description></item>
/// <item><description>The query field has either <see cref="SortedNumericDocValues"/> or <see cref="NumericDocValues"/>.</description></item>
/// <item><description>The sort field is of type <c>SortField.Type.LONG</c> or <c>SortField.Type.INT</c>.</description></item>
/// <item><description>The segments must have at most one field value per document (otherwise we cannot easily
///       determine the matching document IDs through a binary search).</description></item>
/// </list>
/// <para>
/// If any of these conditions isn't met, the search is delegated to <c>fallbackQuery</c>.
/// </para>
/// <para>
/// This fallback must be an equivalent range query -- it should produce the same documents and
/// give constant scores. As an example, an <see cref="IndexSortSortedNumericDocValuesRangeQuery"/> might
/// be constructed as follows:
/// </para>
/// <code>
///   String field = "field";
///   long lowerValue = 0, long upperValue = 10;
///   Query fallbackQuery = LongPoint.newRangeQuery(field, lowerValue, upperValue);
///   Query rangeQuery = new IndexSortSortedNumericDocValuesRangeQuery(
///       field, lowerValue, upperValue, fallbackQuery);
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IndexSortSortedNumericDocValuesRangeQuery : NumericDocValuesRangeQuery
{
    private readonly Query fallbackQuery;
    /// <summary>
    /// Creates a new <see cref="Lucene.Search.IndexSortSortedNumericDocValuesRangeQuery"/>.
    /// </summary>
    /// <param name="field">The field name.</param>
    /// <param name="lowerValue">The lower end of the range (inclusive).</param>
    /// <param name="upperValue">The upper end of the range (exclusive).</param>
    /// <param name="fallbackQuery">A query to fall back to if the optimization cannot be applied.</param>
    public IndexSortSortedNumericDocValuesRangeQuery(string field, long lowerValue, long upperValue, Query fallbackQuery) : base(field, lowerValue, upperValue)
    {
        this.fallbackQuery = fallbackQuery;
    }

    public virtual Query GetFallbackQuery()
    {
        return fallbackQuery;
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || !SameClassAs(o))
            return false;
        IndexSortSortedNumericDocValuesRangeQuery that = (IndexSortSortedNumericDocValuesRangeQuery)o;
        return lowerValue == that.lowerValue && upperValue == that.upperValue && Objects.Equals(field, that.field) && Objects.Equals(fallbackQuery, that.fallbackQuery);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field?.GetHashCode() ?? 0, lowerValue.GetHashCode(), upperValue.GetHashCode(), fallbackQuery?.GetHashCode() ?? 0);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
            fallbackQuery.Visit(visitor);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder b = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            b.Append(this.field).Append(":");
        }

        return b.Append("[").Append(lowerValue).Append(" TO ").Append(upperValue).Append("]").ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (lowerValue == long.MinValue && upperValue == long.MaxValue)
        {
            return new FieldExistsQuery(field);
        }

        Query rewrittenFallback = fallbackQuery.Rewrite(indexSearcher);
        // This query matches the same documents as its fallback, so if the fallback simplifies to a
        // terminal query - match-all, match-none, or field-exists (e.g. a range covering every value of
        // a sparse field) - the index-sort optimization adds nothing and we return it directly.
        if (rewrittenFallback.GetType() == typeof(MatchAllDocsQuery) || rewrittenFallback.GetType() == typeof(MatchNoDocsQuery) || rewrittenFallback.GetType() == typeof(FieldExistsQuery))
        {
            return rewrittenFallback;
        }

        if (rewrittenFallback == fallbackQuery)
        {
            return this;
        }
        else
        {
            return new IndexSortSortedNumericDocValuesRangeQuery(field, lowerValue, upperValue, rewrittenFallback);
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight fallbackWeight = fallbackQuery.CreateWeight(searcher, scoreMode, boost);
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode, fallbackWeight);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IteratorAndCount itAndCount = this.pclass.GetDocIdSetIteratorOrNull(context);
            if (itAndCount != null)
            {
                DocIdSetIterator disi = itAndCount.it;
                return ConstantScoreScorerSupplier.FromIterator(disi, Score(), scoreMode, context.Reader().MaxDoc());
            }

            return fallbackWeight.ScorerSupplier(context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            // Both queries should always return the same values, so we can just check
            // if the fallback query is cacheable.
            return fallbackWeight.IsCacheable(ctx);
        }

        public override int Count(LeafReaderContext context)
        {
            // With blocks only the parent documents are sorted, so neither the doc values nor the
            // points follow the doc-ID order and the shortcuts below don't apply.
            if (context.Reader().HasDeletions() == false && context.Reader().GetMetaData().hasBlocks == false)
            {
                if (this.pclass.lowerValue > this.pclass.upperValue)
                {
                    return 0;
                }

                IteratorAndCount itAndCount = null;
                LeafReader reader = context.Reader();
                // first use bkd optimization if possible
                SortedNumericDocValues sortedNumericValues = DocValues.GetSortedNumeric(reader, this.pclass.field);
                NumericDocValues numericValues = DocValues.UnwrapSingleton(sortedNumericValues);
                PointValues pointValues = reader.GetPointValues(this.pclass.field);
                if (pointValues != null && pointValues.GetDocCount() == reader.MaxDoc())
                {
                    itAndCount = this.pclass.GetDocIdSetIteratorOrNullFromBkd(context, numericValues);
                }

                if (itAndCount != null && itAndCount.count != -1)
                {
                    return itAndCount.count;
                }

                // use index sort optimization if possible
                SortField primarySortField = Sort.GetPrimarySortField(reader);
                // The index sort only reflects one value per document, so it can't be used for count
                // when a document has several values.
                if (numericValues != null && primarySortField != null && primarySortField.GetField().Equals(this.pclass.field))
                {
                    SortField.Type sortFieldType = GetSortFieldType(primarySortField);
                    // The index sort optimization is only supported for Type.INT and Type.LONG
                    if (sortFieldType == SortField.Type.INT || sortFieldType == SortField.Type.LONG)
                    {
                        object missingValue = primarySortField.GetMissingValue();
                        long missingLongValue = missingValue == null ? 0L : Convert.ToInt64(missingValue, CultureInfo.InvariantCulture);
                        // all documents have docValues or missing value falls outside the range
                        if ((pointValues != null && pointValues.GetDocCount() == reader.MaxDoc()) || (missingLongValue < this.pclass.lowerValue || missingLongValue > this.pclass.upperValue))
                        {
                            itAndCount = this.pclass.GetDocIdSetIterator(primarySortField, sortFieldType, context, numericValues);
                        }

                        if (itAndCount != null && itAndCount.count != -1)
                        {
                            return itAndCount.count;
                        }
                    }
                }
            }

            return fallbackWeight.Count(context);
        }

        private readonly IndexSortSortedNumericDocValuesRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        private readonly Weight fallbackWeight;
        public AnonymousConstantScoreWeight(Query query, float boost, IndexSortSortedNumericDocValuesRangeQuery pclass, ScoreMode scoreMode, Weight fallbackWeight) : base(query, boost)
        {
            this.pclass = pclass;
            this.scoreMode = scoreMode;
            this.fallbackWeight = fallbackWeight;
            this.scoreMode = scoreMode;
        }
    }

    private class ValueAndDoc
    {
        internal byte[] value;
        internal int docID;
        internal bool done;
    }

    /// <summary>
    /// Move to the minimum leaf node that has at least one value that is greater than (or equal to if
    /// <c>allowEqual</c>) <c>value</c>, and return the next greater value on this block. Upon
    /// returning, the <c>pointTree</c> must be on the leaf node where the value was found.
    /// </summary>
    private static ValueAndDoc FindNextValue(PointValues.PointTree pointTree, byte[] value, bool allowEqual, ArrayUtil.ByteArrayComparator comparator, bool lastDoc)
    {
        int cmp = comparator(pointTree.GetMaxPackedValue(), 0, value, 0);
        if (cmp < 0 || (cmp == 0 && allowEqual == false))
        {
            return null;
        }

        if (pointTree.MoveToChild() == false)
        {
            ValueAndDoc vd = new ValueAndDoc();
            pointTree.VisitDocValues(new AnonymousIntersectVisitor(vd, comparator, lastDoc, value, allowEqual));
            if (vd.value != null)
            {
                return vd;
            }
            else
            {
                return null;
            }
        }

        // Recurse
        do
        {
            ValueAndDoc vd = FindNextValue(pointTree, value, allowEqual, comparator, lastDoc);
            if (vd != null)
            {
                return vd;
            }
        }
        while (pointTree.MoveToSibling());
        bool moved = pointTree.MoveToParent();
        if (Asserts.Enabled && !moved)
            throw new InvalidOperationException("moved");
        return null;
    }

    private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
    {
        private ValueAndDoc vd;
        private ByteArrayComparator comparator;
        private bool lastDoc;
        private byte[] value;
        private bool allowEqual;

        public AnonymousIntersectVisitor(ValueAndDoc vd, ByteArrayComparator comparator, bool lastDoc, byte[] value, bool allowEqual)
        {
            this.vd = vd;
            this.comparator = comparator;
            this.lastDoc = lastDoc;
            this.value = value;
            this.allowEqual = allowEqual;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (vd.value == null)
            {
                int cmp = comparator(packedValue, 0, value, 0);
                if (cmp > 0 || (cmp == 0 && allowEqual))
                {
                    vd.value = (byte[])packedValue.Clone();
                    vd.docID = docID;
                }
            }
            else if (lastDoc && vd.done == false)
            {
                int cmp = comparator(packedValue, 0, vd.value, 0);
                if (Asserts.Enabled && !(cmp >= 0))
                    throw new InvalidOperationException("cmp>=0");
                if (cmp > 0)
                {
                    vd.done = true;
                }
                else
                {
                    vd.docID = docID;
                }
            }
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    /// <summary>
    /// Find the next value that is greater than (or equal to if <c>allowEqual</c>) and return either
    /// its first doc ID or last doc ID depending on <c>lastDoc</c>. This method returns -1 if there
    /// is no greater value in the dataset.
    /// </summary>
    private static int NextDoc(PointValues.PointTree pointTree, byte[] value, bool allowEqual, ArrayUtil.ByteArrayComparator comparator, bool lastDoc)
    {
        ValueAndDoc vd = FindNextValue(pointTree, value, allowEqual, comparator, lastDoc);
        if (vd == null)
        {
            return -1;
        }

        if (lastDoc == false || vd.done)
        {
            return vd.docID;
        }

        // We found the next value, now we need the last doc ID.
        int doc = LastDoc(pointTree, vd.value, comparator);
        if (doc == -1)
        {
            // vd.docID was actually the last doc ID
            return vd.docID;
        }
        else
        {
            return doc;
        }
    }

    /// <summary>
    /// Compute the last doc ID that matches the given value and is stored on a leaf node that compares
    /// greater than the current leaf node that the provided <see cref="PointTree"/> is positioned on. This
    /// returns -1 if no other leaf node contains the provided <c>value</c>.
    /// </summary>
    private static int LastDoc(PointValues.PointTree pointTree, byte[] value, ArrayUtil.ByteArrayComparator comparator)
    {
        // Create a stack of nodes that may contain value that we'll use to search for the last leaf
        // node that contains `value`.
        // While the logic looks a bit complicated due to the fact that the PointTree API doesn't allow
        // moving back to previous siblings, this effectively performs a binary search.
        ArrayDeque<PointValues.PointTree> stack = new ArrayDeque<PointTree>();
        while (true)
        {
            // Move to the next node
            while (pointTree.MoveToSibling() == false)
            {
                if (pointTree.MoveToParent() == false)
                {
                    // No next node
                    goto outerEnd;
                }
            }

            int cmp = comparator(pointTree.GetMinPackedValue(), 0, value, 0);
            if (cmp > 0)
            {
                // This node doesn't have `value`, so next nodes can't either
                break;
            }

            stack.Push(pointTree.Clone());
        }
    outerEnd:

        while (stack.IsEmpty() == false)
        {
            PointValues.PointTree next = stack.Pop();
            if (next.MoveToChild() == false)
            {
                int[] lastDoc = new[]
                {
                    -1
                };
                next.VisitDocValues(new AnonymousIntersectVisitor1(comparator, value, lastDoc));
                if (lastDoc[0] != -1)
                {
                    return lastDoc[0];
                }
            }
            else
            {
                do
                {
                    int cmp = comparator(next.GetMinPackedValue(), 0, value, 0);
                    if (cmp > 0)
                    {
                        // This node doesn't have `value`, so next nodes can't either
                        break;
                    }

                    stack.Push(next.Clone());
                }
                while (next.MoveToSibling());
            }
        }

        return -1;
    }

    private sealed class AnonymousIntersectVisitor1 : PointValues.IntersectVisitor
    {
        private ByteArrayComparator comparator;
        private byte[] value;
        private int[] lastDoc;

        public AnonymousIntersectVisitor1(ByteArrayComparator comparator, byte[] value, int[] lastDoc)
        {
            this.comparator = comparator;
            this.value = value;
            this.lastDoc = lastDoc;
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            int cmp = comparator(value, 0, packedValue, 0);
            if (cmp == 0)
            {
                lastDoc[0] = docID;
            }
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    private bool MatchNone(PointValues points, byte[] queryLowerPoint, byte[] queryUpperPoint)
    {
        if (Asserts.Enabled && !(points.GetNumDimensions() == 1))
            throw new InvalidOperationException("points.GetNumDimensions()==1");
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(points.GetBytesPerDimension());
        return comparator(points.GetMinPackedValue(), 0, queryUpperPoint, 0) > 0 || comparator(points.GetMaxPackedValue(), 0, queryLowerPoint, 0) < 0;
    }

    private bool MatchAll(PointValues points, byte[] queryLowerPoint, byte[] queryUpperPoint)
    {
        if (Asserts.Enabled && !(points.GetNumDimensions() == 1))
            throw new InvalidOperationException("points.GetNumDimensions()==1");
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(points.GetBytesPerDimension());
        return comparator(points.GetMinPackedValue(), 0, queryLowerPoint, 0) >= 0 && comparator(points.GetMaxPackedValue(), 0, queryUpperPoint, 0) <= 0;
    }

    private IteratorAndCount GetDocIdSetIteratorOrNullFromBkd(LeafReaderContext context, DocIdSetIterator @delegate)
    {
        SortField primarySortField = Sort.GetPrimarySortField(context.Reader());
        if (primarySortField == null || primarySortField.GetField().Equals(field) == false)
        {
            return null;
        }

        bool reverse = primarySortField.GetReverse();
        PointValues points = context.Reader().GetPointValues(field);
        if (points == null)
        {
            return null;
        }

        if (points.GetNumDimensions() != 1)
        {
            return null;
        }

        if (points.GetBytesPerDimension() != sizeof(long) && points.GetBytesPerDimension() != sizeof(int))
        {
            return null;
        }

        if (points.Size() != points.GetDocCount())
        {
            return null;
        }

        if (Asserts.Enabled && !(lowerValue <= upperValue))
            throw new InvalidOperationException("lowerValue<=upperValue");
        byte[] queryLowerPoint;
        byte[] queryUpperPoint;
        if (points.GetBytesPerDimension() == sizeof(int))
        {
            queryLowerPoint = IntPoint.Pack((int)lowerValue).bytes;
            queryUpperPoint = IntPoint.Pack((int)upperValue).bytes;
        }
        else
        {
            queryLowerPoint = LongPoint.Pack(lowerValue).bytes;
            queryUpperPoint = LongPoint.Pack(upperValue).bytes;
        }

        if (MatchNone(points, queryLowerPoint, queryUpperPoint))
        {
            return IteratorAndCount.Empty();
        }

        if (MatchAll(points, queryLowerPoint, queryUpperPoint))
        {
            int maxDoc = context.Reader().MaxDoc();
            if (points.GetDocCount() == maxDoc)
            {
                return IteratorAndCount.All(maxDoc);
            }
            else
            {
                return IteratorAndCount.SparseRange(0, maxDoc, @delegate);
            }
        }

        int minDocId, maxDocId;
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(points.GetBytesPerDimension());
        if (reverse)
        {
            minDocId = NextDoc(points.GetPointTree(), queryUpperPoint, false, comparator, true) + 1;
        }
        else
        {
            minDocId = NextDoc(points.GetPointTree(), queryLowerPoint, true, comparator, false);
            if (minDocId == -1)
            {
                // No matches
                return IteratorAndCount.Empty();
            }
        }

        if (reverse)
        {
            maxDocId = NextDoc(points.GetPointTree(), queryLowerPoint, true, comparator, true) + 1;
            if (maxDocId == 0)
            {
                // No matches
                return IteratorAndCount.Empty();
            }
        }
        else
        {
            maxDocId = NextDoc(points.GetPointTree(), queryUpperPoint, false, comparator, false);
            if (maxDocId == -1)
            {
                maxDocId = context.Reader().MaxDoc();
            }
        }

        if (minDocId == maxDocId)
        {
            return IteratorAndCount.Empty();
        }

        if (points.GetDocCount() == context.Reader().MaxDoc())
        {
            return IteratorAndCount.DenseRange(minDocId, maxDocId);
        }
        else
        {
            return IteratorAndCount.SparseRange(minDocId, maxDocId, @delegate);
        }
    }

    private IteratorAndCount GetDocIdSetIteratorOrNull(LeafReaderContext context)
    {
        if (lowerValue > upperValue)
        {
            return IteratorAndCount.Empty();
        }

        if (context.Reader().GetMetaData().hasBlocks)
        {
            // With blocks only the parent documents are sorted, so neither the doc values nor the
            // points follow the doc-ID order and the shortcuts below don't apply.
            return null;
        }

        SortedNumericDocValues sortedNumericValues = DocValues.GetSortedNumeric(context.Reader(), field);
        NumericDocValues numericValues = DocValues.UnwrapSingleton(sortedNumericValues);
        if (numericValues != null)
        {
            IteratorAndCount itAndCount = GetDocIdSetIteratorOrNullFromBkd(context, numericValues);
            if (itAndCount != null)
            {
                return itAndCount;
            }

            SortField primarySortField = Sort.GetPrimarySortField(context.Reader());
            if (primarySortField != null && primarySortField.GetField().Equals(field))
            {
                SortField.Type sortFieldType = GetSortFieldType(primarySortField);
                // The index sort optimization is only supported for Type.INT and Type.LONG
                if (sortFieldType == SortField.Type.INT || sortFieldType == SortField.Type.LONG)
                {
                    return GetDocIdSetIterator(primarySortField, sortFieldType, context, numericValues);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// <para>
    /// Computes the document IDs that lie within the range [lowerValue, upperValue] by performing
    /// binary search on the field's doc values.
    /// </para>
    /// <para>
    /// Because doc values only allow forward iteration, we need to reload the field comparator
    /// every time the binary search accesses an earlier element.
    /// </para>
    /// <para>
    /// We must also account for missing values when performing the binary search. For this reason,
    /// we load the <c>FieldComparator</c> instead of checking the docvalues directly. The returned
    /// <see cref="DocIdSetIterator"/> makes sure to wrap the original docvalues to skip over documents with
    /// no value.
    /// </para>
    /// </summary>
    private IteratorAndCount GetDocIdSetIterator(SortField sortField, SortField.Type sortFieldType, LeafReaderContext context, DocIdSetIterator @delegate)
    {
        long lower = sortField.GetReverse() ? upperValue : lowerValue;
        long upper = sortField.GetReverse() ? lowerValue : upperValue;
        int maxDoc = context.Reader().MaxDoc();
        // Perform a binary search to find the first document with value >= lower.
        ValueComparator comparator = LoadComparator(sortField, sortFieldType, lower, context);
        int low = 0;
        int high = maxDoc - 1;
        while (low <= high)
        {
            int mid = (low + high) >>> 1;
            if (comparator(mid) <= 0)
            {
                high = mid - 1;
                comparator = LoadComparator(sortField, sortFieldType, lower, context);
            }
            else
            {
                low = mid + 1;
            }
        }

        int firstDocIdInclusive = high + 1;
        // Perform a binary search to find the first document with value > upper.
        // Since we know that upper >= lower, we can initialize the lower bound
        // of the binary search to the result of the previous search.
        comparator = LoadComparator(sortField, sortFieldType, upper, context);
        low = firstDocIdInclusive;
        high = maxDoc - 1;
        while (low <= high)
        {
            int mid = (low + high) >>> 1;
            if (comparator(mid) < 0)
            {
                high = mid - 1;
                comparator = LoadComparator(sortField, sortFieldType, upper, context);
            }
            else
            {
                low = mid + 1;
            }
        }

        int lastDocIdExclusive = high + 1;
        if (firstDocIdInclusive == lastDocIdExclusive)
        {
            return IteratorAndCount.Empty();
        }

        object missingValue = sortField.GetMissingValue();
        LeafReader reader = context.Reader();
        PointValues pointValues = reader.GetPointValues(field);
        long missingLongValue = missingValue == null ? 0L : Convert.ToInt64(missingValue, CultureInfo.InvariantCulture);
        // all documents have docValues or missing value falls outside the range
        if ((pointValues != null && pointValues.GetDocCount() == reader.MaxDoc()) || (missingLongValue < lowerValue || missingLongValue > upperValue))
        {
            return IteratorAndCount.DenseRange(firstDocIdInclusive, lastDocIdExclusive);
        }
        else
        {
            return IteratorAndCount.SparseRange(firstDocIdInclusive, lastDocIdExclusive, @delegate);
        }
    }

    /// <summary>
    /// Compares the given document's value with a stored reference value.
    /// </summary>
    private delegate int ValueComparator(int docID);

    private static ValueComparator LoadComparator(SortField sortField, SortField.Type type, long topValue, LeafReaderContext context)
    {
        FieldComparator fieldComparator = (FieldComparator)sortField.GetComparator(1, Pruning.NONE);
        if (type == SortField.Type.INT)
        {
            fieldComparator.SetTopValue((int)topValue);
        }
        else
        {
            // Since we support only Type.INT and Type.LONG, assuming LONG for all other cases
            fieldComparator.SetTopValue(topValue);
        }

        LeafFieldComparator leafFieldComparator = fieldComparator.GetLeafComparator(context);
        int direction = sortField.GetReverse() ? -1 : 1;
        return (doc) =>
        {
            int value = leafFieldComparator.CompareTop(doc);
            return direction * value;
        };
    }

    private static SortField.Type GetSortFieldType(SortField sortField)
    {
        // We expect the sortField to be SortedNumericSortField
        if (sortField is SortedNumericSortField snsf)
        {
            return snsf.GetNumericType();
        }
        else
        {
            return sortField.GetType();
        }
    }

    /// <summary>
    /// Provides a <c>DocIdSetIterator</c> along with an accurate count of documents provided by the
    /// iterator (or <c>-1</c> if an accurate count is unknown).
    /// </summary>
    private record IteratorAndCount(DocIdSetIterator it, int count)
    {
        internal static IteratorAndCount Empty()
        {
            return new IteratorAndCount(DocIdSetIterator.Empty(), 0);
        }

        internal static IteratorAndCount All(int maxDoc)
        {
            return new IteratorAndCount(DocIdSetIterator.All(maxDoc), maxDoc);
        }

        internal static IteratorAndCount DenseRange(int minDoc, int maxDoc)
        {
            return new IteratorAndCount(DocIdSetIterator.Range(minDoc, maxDoc), maxDoc - minDoc);
        }

        internal static IteratorAndCount SparseRange(int minDoc, int maxDoc, DocIdSetIterator @delegate)
        {
            return new IteratorAndCount(new BoundedDocIdSetIterator(minDoc, maxDoc, @delegate), -1);
        }
    }

    /// <summary>
    /// A doc ID set iterator that wraps a delegate iterator and only returns doc IDs in the range
    /// [firstDocInclusive, lastDoc).
    /// </summary>
    private class BoundedDocIdSetIterator : AbstractDocIdSetIterator
    {
        private readonly int firstDoc;
        private readonly int lastDoc;
        private readonly DocIdSetIterator @delegate;
        internal BoundedDocIdSetIterator(int firstDoc, int lastDoc, DocIdSetIterator @delegate)
        {
            if (Asserts.Enabled && !(@delegate != null))
                throw new InvalidOperationException("@delegate!=null");
            this.firstDoc = firstDoc;
            this.lastDoc = lastDoc;
            this.@delegate = @delegate;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target < firstDoc)
            {
                target = firstDoc;
            }

            int result = @delegate.Advance(target);
            if (result < lastDoc)
            {
                doc = result;
            }
            else
            {
                doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override long Cost()
        {
            return Math.Min(@delegate.Cost(), lastDoc - firstDoc);
        }
    }
}

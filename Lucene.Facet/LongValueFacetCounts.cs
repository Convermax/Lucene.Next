using System.Text;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;
using LongValues = Lucene.Search.LongValues;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet;

/// <summary>
/// <see cref="Facets"/> implementation that computes counts for all unique long values, more efficiently
/// counting small values (0-1023) using an int array, and switching to a <c>HashMap</c> for
/// values above 1023. Retrieve all facet counts, in value order, with <see cref="AllChildrenSortByValue"/>, or get all children with no ordering requirements with <see cref="GetAllChildren(string, string[])"/>, or get the topN values sorted by count with <see cref="GetTopChildren(int, string, string[])"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LongValueFacetCounts : Facets
{
    /// <summary>
    /// Used for all values that are &lt; 1K.
    /// </summary>
    private int[] counts;

    /// <summary>
    /// Used for all values that are &gt;= 1K.
    /// </summary>
    private LongIntHashMap hashCounts;

    /// <summary>
    /// Whether-or-not counters have been initialized.
    /// </summary>
    private bool initialized;

    /// <summary>
    /// Field being counted.
    /// </summary>
    private readonly string field;

    /// <summary>
    /// Total value count. For single-value cases, this is the subset of hits that had a value for this
    /// field.
    /// </summary>
    private int totCount;

    /// <summary>
    /// Create <c>LongValueFacetCounts</c>, using either single-valued <see cref="NumericDocValues"/> or
    /// multi-valued <see cref="SortedNumericDocValues"/> from the specified field (depending on what has
    /// been indexed).
    /// </summary>
    public LongValueFacetCounts(string field, FacetsCollector hits) : this(field, (LongValuesSource)null, hits)
    {
    }

    /// <summary>
    /// Create <c>LongValueFacetCounts</c>, using the provided <see cref="LongValuesSource"/> if non-null.
    /// If <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used.
    /// </summary>
    public LongValueFacetCounts(string field, LongValuesSource valueSource, FacetsCollector hits)
    {
        this.field = field;
        if (valueSource != null)
        {
            Count(valueSource, hits.GetMatchingDocs());
        }
        else
        {
            Count(field, hits.GetMatchingDocs());
        }
    }

    /// <summary>
    /// Create <c>LongValueFacetCounts</c>, using the provided <see cref="MultiLongValuesSource"/> if
    /// non-null. If <c>valuesSource</c> is null, doc values from the provided <c>field</c> will be
    /// used.
    /// </summary>
    public LongValueFacetCounts(string field, MultiLongValuesSource valuesSource, FacetsCollector hits)
    {
        this.field = field;
        if (valuesSource != null)
        {
            LongValuesSource singleValues = MultiLongValuesSource.UnwrapSingleton(valuesSource);
            if (singleValues != null)
            {
                Count(singleValues, hits.GetMatchingDocs());
            }
            else
            {
                Count(valuesSource, hits.GetMatchingDocs());
            }
        }
        else
        {
            Count(field, hits.GetMatchingDocs());
        }
    }

    /// <summary>
    /// Counts all facet values for this reader. This produces the same result as computing facets on a
    /// <see cref="Lucene.Search.MatchAllDocsQuery"/>, but is more efficient.
    /// </summary>
    public LongValueFacetCounts(string field, IndexReader reader) : this(field, (LongValuesSource)null, reader)
    {
    }

    /// <summary>
    /// Counts all facet values for the provided <see cref="LongValuesSource"/> if non-null. If <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used. This produces
    /// the same result as computing facets on a <see cref="Lucene.Search.MatchAllDocsQuery"/>,
    /// but is more efficient.
    /// </summary>
    public LongValueFacetCounts(string field, LongValuesSource valueSource, IndexReader reader)
    {
        this.field = field;
        InitializeCounters();
        if (valueSource != null)
        {
            CountAll(reader, valueSource);
        }
        else
        {
            CountAll(reader, field);
        }
    }

    /// <summary>
    /// Counts all facet values for the provided <see cref="MultiLongValuesSource"/> if non-null. If <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used. This produces
    /// the same result as computing facets on a <see cref="Lucene.Search.MatchAllDocsQuery"/>,
    /// but is more efficient.
    /// </summary>
    public LongValueFacetCounts(string field, MultiLongValuesSource valuesSource, IndexReader reader)
    {
        this.field = field;
        InitializeCounters();
        if (valuesSource != null)
        {
            LongValuesSource singleValued = MultiLongValuesSource.UnwrapSingleton(valuesSource);
            if (singleValued != null)
            {
                CountAll(reader, singleValued);
            }
            else
            {
                CountAll(reader, valuesSource);
            }
        }
        else
        {
            CountAll(reader, field);
        }
    }

    private void InitializeCounters()
    {
        if (initialized)
        {
            return;
        }

        if (Asserts.Enabled && !(counts == null && hashCounts == null))
            throw new InvalidOperationException("counts==null&&hashCounts==null");
        initialized = true;
        counts = new int[1024];
        hashCounts = new LongIntHashMap();
    }

    /// <summary>
    /// Counts from the provided valueSource.
    /// </summary>
    private void Count(LongValuesSource valueSource, IList<MatchingDocs> matchingDocs)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            InitializeCounters();

            LongValues fv = valueSource.GetValues(hits.Context, null);

            // NOTE: this is not as efficient as working directly with the doc values APIs in the sparse
            // case
            // because we are doing a linear scan across all hits, but this API is more flexible since a
            // LongValuesSource can compute interesting values at query time
            DocIdSetIterator docs = hits.Bits.GetIterator();
            for (int doc = docs.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (fv.AdvanceExact(doc))
                {
                    Increment(fv.LongValue());
                    totCount++;
                }

                doc = docs.NextDoc();
            }
        }
    }

    /// <summary>
    /// Counts from the provided valuesSource.
    /// </summary>
    private void Count(MultiLongValuesSource valuesSource, IList<MatchingDocs> matchingDocs)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            InitializeCounters();

            MultiLongValues multiValues = valuesSource.GetValues(hits.Context);

            DocIdSetIterator docs = hits.Bits.GetIterator();
            for (int doc = docs.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (multiValues.AdvanceExact(doc))
                {
                    long limit = multiValues.ValueCount;
                    if (limit > 0)
                    {
                        totCount++;
                    }

                    long previousValue = 0;
                    for (int i = 0; i < limit; i++)
                    {
                        long value = multiValues.NextValue();
                        // do not increment the count for duplicate values
                        if (i == 0 || value != previousValue)
                        {
                            Increment(value);
                            previousValue = value;
                        }
                    }
                }

                doc = docs.NextDoc();
            }
        }
    }

    /// <summary>
    /// Counts from the field's indexed doc values.
    /// </summary>
    private void Count(string field, IList<MatchingDocs> matchingDocs)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            InitializeCounters();

            SortedNumericDocValues multiValues = DocValues.GetSortedNumeric(hits.Context.Reader, field);
            NumericDocValues singleValues = DocValues.UnwrapSingleton(multiValues);

            if (singleValues != null)
            {
                DocIdSetIterator it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), singleValues));

                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    Increment(singleValues.LongValue);
                    totCount++;
                }
            }
            else
            {
                DocIdSetIterator it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), multiValues));

                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    int limit = multiValues.DocValueCount;
                    if (limit > 0)
                    {
                        totCount++;
                    }

                    long previousValue = 0;
                    for (int i = 0; i < limit; i++)
                    {
                        long value = multiValues.NextValue();
                        // do not increment the count for duplicate values
                        if (i == 0 || value != previousValue)
                        {
                            Increment(value);
                            previousValue = value;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Count everything in the provided valueSource.
    /// </summary>
    private void CountAll(IndexReader reader, LongValuesSource valueSource)
    {
        foreach (LeafReaderContext context in reader.Leaves)
        {
            LongValues fv = valueSource.GetValues(context, null);
            int maxDoc = context.Reader.MaxDoc;

            for (int doc = 0; doc < maxDoc; doc++)
            {
                // Skip missing docs:
                if (fv.AdvanceExact(doc))
                {
                    Increment(fv.LongValue());
                    totCount++;
                }
            }
        }
    }

    /// <summary>
    /// Count everything in the provided valueSource.
    /// </summary>
    private void CountAll(IndexReader reader, MultiLongValuesSource valueSource)
    {
        foreach (LeafReaderContext context in reader.Leaves)
        {
            MultiLongValues multiValues = valueSource.GetValues(context);
            int maxDoc = context.Reader.MaxDoc;

            for (int doc = 0; doc < maxDoc; doc++)
            {
                // Skip missing docs:
                if (multiValues.AdvanceExact(doc))
                {
                    long limit = multiValues.ValueCount;
                    if (limit > 0)
                    {
                        totCount++;
                    }

                    long previousValue = 0;
                    for (int i = 0; i < limit; i++)
                    {
                        long value = multiValues.NextValue();
                        // do not increment the count for duplicate values
                        if (i == 0 || value != previousValue)
                        {
                            Increment(value);
                            previousValue = value;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Count everything in the specified field.
    /// </summary>
    private void CountAll(IndexReader reader, string field)
    {
        foreach (LeafReaderContext context in reader.Leaves)
        {
            SortedNumericDocValues multiValues = DocValues.GetSortedNumeric(context.Reader, field);
            NumericDocValues singleValues = DocValues.UnwrapSingleton(multiValues);

            IBits liveDocs = context.Reader.LiveDocs;

            DocIdSetIterator valuesIt = singleValues != null ? singleValues : multiValues;
            valuesIt = (liveDocs != null) ? FacetUtils.LiveDocsDISI(valuesIt, liveDocs) : valuesIt;

            if (singleValues != null)
            {
                for (int doc = valuesIt.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = valuesIt.NextDoc())
                {
                    totCount++;
                    Increment(singleValues.LongValue);
                }
            }
            else
            {
                for (int doc = valuesIt.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = valuesIt.NextDoc())
                {
                    int limit = multiValues.DocValueCount;
                    if (limit > 0)
                    {
                        totCount++;
                    }

                    long previousValue = 0;
                    for (int i = 0; i < limit; i++)
                    {
                        long value = multiValues.NextValue();
                        // do not increment the count for duplicate values
                        if (i == 0 || value != previousValue)
                        {
                            Increment(value);
                            previousValue = value;
                        }
                    }
                }
            }
        }
    }

    private void Increment(long value)
    {
        if (value >= 0 && value < counts.Length)
        {
            counts[(int)value]++;
        }
        else
        {
            hashCounts.AddTo(value, 1);
        }
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        ValidateDimAndPathForGetChildren(dim, path);

        if (initialized == false)
        {
            // nothing was counted (either no hits or no values for all hits):
            if (Asserts.Enabled && !(totCount == 0))
                throw new InvalidOperationException("totCount==0");
            return new FacetResult(field, new string[0], totCount, new LabelAndValue[0], 0);
        }

        IList<LabelAndValue> labelValues = new List<LabelAndValue>();
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] != 0)
            {
                labelValues.Add(new LabelAndValue(JavaText.Format(i), counts[i]));
            }
        }

        if (hashCounts.Count != 0)
        {
            foreach (LongIntHashMap.LongIntCursor c in hashCounts)
            {
                int count = c.value;
                if (count != 0)
                {
                    labelValues.Add(new LabelAndValue(JavaText.Format(c.key), c.value));
                }
            }
        }

        return new FacetResult(field, new string[0], totCount, labelValues.ToArray(), labelValues.Count);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        ValidateDimAndPathForGetChildren(dim, path);

        if (initialized == false)
        {
            // nothing was counted (either no hits or no values for all hits):
            if (Asserts.Enabled && !(totCount == 0))
                throw new InvalidOperationException("totCount==0");
            return new FacetResult(field, new string[0], totCount, new LabelAndValue[0], 0);
        }

        // sort by count descending, breaking ties by value ascending:
        PriorityQueue<Entry> pq = PriorityQueue<Entry>.UsingComparator(Math.Min(topN, counts.Length + hashCounts.Count), Comparer<Entry>.Create((a, b) =>
        {
            int cmp = a.count.CompareTo(b.count);
            return cmp != 0 ? cmp : b.value.CompareTo(a.value);
        }));

        int childCount = 0;
        Entry e = null;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] != 0)
            {
                childCount++;
                if (e == null)
                {
                    e = new Entry();
                }

                e.value = i;
                e.count = counts[i];
                e = pq.InsertWithOverflow(e);
            }
        }

        if (hashCounts.Count != 0)
        {
            childCount += hashCounts.Count;
            foreach (LongIntHashMap.LongIntCursor c in hashCounts)
            {
                int count = c.value;
                if (count != 0)
                {
                    if (e == null)
                    {
                        e = new Entry();
                    }

                    e.value = c.key;
                    e.count = count;
                    e = pq.InsertWithOverflow(e);
                }
            }
        }

        LabelAndValue[] results = new LabelAndValue[pq.Count];
        while (pq.Count != 0)
        {
            Entry entry = pq.Pop();
            results[pq.Count] = new LabelAndValue(JavaText.Format(entry.value), entry.count);
        }

        return new FacetResult(field, new string[0], totCount, results, childCount);
    }

    /// <summary>
    /// Reusable hash entry to hold long facet value and int count.
    /// </summary>
    private class Entry
    {
        internal int count;
        internal long value;
    }

    /// <summary>
    /// <para>
    /// Returns all unique values seen, sorted by value. This functionality is very similar to <see cref="GetAllChildren(string, string[])"/>, but it guarantees the returned values will be sorted by
    /// value (while <c>#getAllChildren</c> doesn't guarantee any sort order).
    /// </para>
    /// <para>
    /// Note: If you don't care about the order of children returned, it may be slightly more
    /// efficient to use <see cref="GetAllChildren(string, string[])"/>.
    /// </para>
    /// </summary>
    public virtual FacetResult AllChildrenSortByValue
    {
        get
        {
            if (initialized == false)
            { // nothing was counted (either no hits or no values for all hits):
                if (Asserts.Enabled && !(totCount == 0))
                    throw new InvalidOperationException("totCount==0");
                return new FacetResult(this.field, new string[0], totCount, new LabelAndValue[0], 0);
            }

            IList<LabelAndValue> labelValues = new List<LabelAndValue>(); // compact & sort hash table's arrays by value
            int[] hashCounts = new int[this.hashCounts.Count];
            long[] hashValues = new long[this.hashCounts.Count];
            int upto = 0;
            foreach (LongIntHashMap.LongIntCursor c in this.hashCounts)
            {
                if (c.value != 0)
                {
                    hashCounts[upto] = c.value;
                    hashValues[upto] = c.key;
                    upto++;
                }
            }

            if (Asserts.Enabled && !(upto == this.hashCounts.Count))
                throw new InvalidOperationException("upto=" + upto + " hashCounts.size=" + this.hashCounts.Count);
            new AnonymousInPlaceMergeSorter(hashValues, hashCounts).Sort(0, upto);
            bool countsAdded = false;
            for (int i = 0; i < upto; i++)
            {
                if (countsAdded == false && hashValues[i] >= counts.Length)
                {
                    countsAdded = true;
                    AppendCounts(labelValues);
                }

                labelValues.Add(new LabelAndValue(JavaText.Format(hashValues[i]), hashCounts[i]));
            }

            if (countsAdded == false)
            {
                AppendCounts(labelValues);
            }

            return new FacetResult(this.field, new string[0], totCount, labelValues.ToArray(), labelValues.Count);
        }
    }

    private sealed class AnonymousInPlaceMergeSorter(long[] hashValues, int[] hashCounts) : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            return hashValues[i].CompareTo(hashValues[j]);
        }

        protected override void Swap(int i, int j)
        {
            int x = hashCounts[i];
            hashCounts[i] = hashCounts[j];
            hashCounts[j] = x;

            long y = hashValues[j];
            hashValues[j] = hashValues[i];
            hashValues[i] = y;
        }
    }

    private void AppendCounts(IList<LabelAndValue> labelValues)
    {
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] != 0)
            {
                labelValues.Add(new LabelAndValue(JavaText.Format(i), counts[i]));
            }
        }
    }

    private void ValidateDimAndPathForGetChildren(string dim, params string[] path)
    {
        if (dim.Equals(field) == false)
        {
            throw new ArgumentException("invalid dim \"" + dim + "\"; should be \"" + field + "\"");
        }

        if (path.Length != 0)
        {
            throw new ArgumentException("path.length should be 0");
        }
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        // TODO: should we impl this?
        throw new NotSupportedException();
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);
        return Collections.SingletonList(GetTopChildren(topN, field));
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("LongValueFacetCounts totCount=");
        b.Append(totCount);
        if (initialized)
        {
            b.Append(":\n");
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] != 0)
                {
                    b.Append("  ");
                    b.Append(i);
                    b.Append(" -> count=");
                    b.Append(counts[i]);
                    b.Append('\n');
                }
            }

            if (hashCounts.Count != 0)
            {
                foreach (LongIntHashMap.LongIntCursor c in hashCounts)
                {
                    if (c.value != 0)
                    {
                        b.Append("  ");
                        b.Append(c.key);
                        b.Append(" -> count=");
                        b.Append(c.value);
                        b.Append('\n');
                    }
                }
            }
        }

        return b.ToString();
    }
}

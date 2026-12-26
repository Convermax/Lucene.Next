using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.RangeOnRange;

public abstract class RangeOnRangeFacetCounts : FacetCountsWithFilterQuery
{
    private readonly string[] labels;

    /// <summary>
    /// Counts, initialized in by subclass.
    /// </summary>
    private readonly int[] counts;

    /// <summary>
    /// Our field name.
    /// </summary>
    private readonly string field;

    /// <summary>
    /// Total number of hits.
    /// </summary>
    private int totCount;

    protected RangeOnRangeFacetCounts(string field, FacetsCollector hits, RangeFieldQuery.QueryType queryType, Query fastMatchQuery, int numEncodedValueBytes, byte[][] encodedRanges, string[] labels) : base(fastMatchQuery)
    {
        if (Asserts.Enabled && !(encodedRanges.Length == labels.Length))
            throw new InvalidOperationException("encodedRanges.Length==labels.Length");
        if (Asserts.Enabled && !(encodedRanges[0].Length % (2 * numEncodedValueBytes) == 0))
            throw new InvalidOperationException("encodedRanges[0].Length%(2*numEncodedValueBytes)==0");

        this.field = field;
        this.labels = labels;
        this.counts = new int[encodedRanges.Length];

        Count(field, hits.GetMatchingDocs(), encodedRanges, numEncodedValueBytes, queryType);
    }

    /// <summary>
    /// Counts from the provided field.
    /// </summary>
    protected virtual void Count(string field, IList<FacetsCollector.MatchingDocs> matchingDocs, byte[][] encodedRanges, int numEncodedValueBytes, RangeFieldQuery.QueryType queryType)
    {
        // TODO: We currently just exhaustively check the ranges in each document with every range in
        // the ranges array.
        // We might be able to do something more efficient here by grouping the ranges array into a
        // space partitioning
        // data structure of some sort.
        int dims = encodedRanges[0].Length / (2 * numEncodedValueBytes);
        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numEncodedValueBytes);

        int missingCount = 0;

        foreach (FacetsCollector.MatchingDocs hits in matchingDocs)
        {
            BinaryRangeDocValues binaryRangeDocValues = new BinaryRangeDocValues(DocValues.GetBinary(hits.Context.Reader, field), dims, numEncodedValueBytes);
            DocIdSetIterator it = CreateIterator(hits);
            if (it == null)
            {
                continue;
            }

            totCount += hits.TotalHits;
            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                if (binaryRangeDocValues.AdvanceExact(doc))
                {
                    bool hasValidRange = false;
                    for (int range = 0; range < encodedRanges.Length; range++)
                    {
                        byte[] encodedRange = encodedRanges[range];
                        byte[] packedRange = binaryRangeDocValues.PackedValue;
                        if (Asserts.Enabled && !(encodedRange.Length == packedRange.Length))
                            throw new InvalidOperationException("encodedRange.Length==packedRange.Length");
                        if (queryType.Matches(encodedRange, packedRange, dims, numEncodedValueBytes, comparator))
                        {
                            counts[range]++;
                            hasValidRange = true;
                        }
                    }

                    if (hasValidRange == false)
                    {
                        missingCount++;
                    }
                }
                else
                {
                    missingCount++;
                }

                doc = it.NextDoc();
            }
        }

        totCount -= missingCount;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// NOTE: This implementation guarantees that ranges will be returned in the order specified by
    /// the user when calling the constructor.
    /// </para>
    /// </summary>
    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        ValidateDimAndPathForGetChildren(dim, path);
        LabelAndValue[] labelValues = new LabelAndValue[counts.Length];
        for (int i = 0; i < counts.Length; i++)
        {
            labelValues[i] = new LabelAndValue(labels[i], counts[i]);
        }

        return new FacetResult(dim, path, totCount, labelValues, labelValues.Length);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        ValidateDimAndPathForGetChildren(dim, path);

        PriorityQueue<Entry> pq = PriorityQueue<Entry>.UsingComparator(Math.Min(topN, counts.Length), Comparer<Entry>.Create((a, b) =>
        {
            int cmp = a.count.CompareTo(b.count);
            return cmp != 0 ? cmp : string.CompareOrdinal(b.label, a.label);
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

                e.label = labels[i];
                e.count = counts[i];
                e = pq.InsertWithOverflow(e);
            }
        }

        LabelAndValue[] results = new LabelAndValue[pq.Count];
        while (pq.Count != 0)
        {
            Entry entry = pq.Pop();
            if (Asserts.Enabled && !(entry != null))
                throw new InvalidOperationException("entry!=null");
            results[pq.Count] = new LabelAndValue(entry.label, entry.count);
        }

        return new FacetResult(dim, path, totCount, results, childCount);
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        throw new NotSupportedException();
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);
        return Collections.SingletonList(GetTopChildren(topN, field));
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

    private sealed class Entry
    {
        internal int count;
        internal string label;
    }
}

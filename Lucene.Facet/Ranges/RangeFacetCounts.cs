using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Ranges;

/// <summary>
/// Base class for range faceting.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class RangeFacetCounts : FacetCountsWithFilterQuery
{
    /// <summary>
    /// Ranges passed to constructor.
    /// </summary>
    protected readonly Range[] ranges;

    /// <summary>
    /// Counts.
    /// </summary>
    protected int[] counts;

    /// <summary>
    /// Our field name.
    /// </summary>
    protected readonly string field;

    /// <summary>
    /// Total number of hits.
    /// </summary>
    protected int totCount;

    /// <summary>
    /// Create <c>RangeFacetCounts</c>
    /// </summary>
    protected RangeFacetCounts(string field, Range[] ranges, Query fastMatchQuery) : base(fastMatchQuery)
    {
        this.field = field;
        this.ranges = ranges;
    }

    protected abstract LongRange[] LongRanges { get; }

    protected virtual long MapDocValue(long l)
    {
        return l;
    }

    internal virtual LongRangeCounter SetupCounter()
    {
        if (Asserts.Enabled && !(counts == null))
            throw new InvalidOperationException("counts==null");
        counts = new int[ranges.Length];
        return LongRangeCounter.Create(LongRanges, counts);
    }

    /// <summary>
    /// Counts from the provided field.
    /// </summary>
    protected virtual void Count(string field, IList<FacetsCollector.MatchingDocs> matchingDocs)
    {
        // load doc values for all segments up front and keep track of whether-or-not we found any that
        // were actually multi-valued. this allows us to optimize the case where all segments contain
        // single-values.
        SortedNumericDocValues[] multiValuedDocVals = null;
        NumericDocValues[] singleValuedDocVals = null;
        bool foundMultiValued = false;

        for (int i = 0; i < matchingDocs.Count; i++)
        {
            FacetsCollector.MatchingDocs hits = matchingDocs[i];
            if (hits.TotalHits == 0)
            {
                continue;
            }

            SortedNumericDocValues multiValues = DocValues.GetSortedNumeric(hits.Context.Reader, field);
            if (multiValuedDocVals == null)
            {
                multiValuedDocVals = new SortedNumericDocValues[matchingDocs.Count];
            }

            multiValuedDocVals[i] = multiValues;

            // only bother trying to unwrap a singleton if we haven't yet seen any true multi-valued cases
            if (foundMultiValued == false)
            {
                NumericDocValues singleValues = DocValues.UnwrapSingleton(multiValues);
                if (singleValues != null)
                {
                    if (singleValuedDocVals == null)
                    {
                        singleValuedDocVals = new NumericDocValues[matchingDocs.Count];
                    }

                    singleValuedDocVals[i] = singleValues;
                }
                else
                {
                    foundMultiValued = true;
                }
            }
        }

        if (multiValuedDocVals == null)
        {
            // no hits or no doc values in all segments. nothing to count:
            return;
        }

        // we only need to keep around one or the other at this point
        if (foundMultiValued)
        {
            singleValuedDocVals = null;
        }
        else
        {
            multiValuedDocVals = null;
        }

        LongRangeCounter counter = SetupCounter();
        long[] blockValues = null;

        int missingCount = 0;

        // if we didn't find any multi-valued cases, we can run a more optimal counting algorithm
        if (foundMultiValued == false)
        {
            for (int i = 0; i < matchingDocs.Count; i++)
            {
                FacetsCollector.MatchingDocs hits = matchingDocs[i];
                DocIdSetIterator it = CreateIterator(hits);
                if (it == null)
                {
                    continue;
                }

                if (Asserts.Enabled && !(singleValuedDocVals != null))
                    throw new InvalidOperationException("singleValuedDocVals!=null");
                NumericDocValues singleValues = singleValuedDocVals[i];

                totCount += hits.TotalHits;
                if (singleValues is { HasBulkRange: true })
                {
                    // every document has a value
                    DocBlocks blocks = new DocBlocks(it, hits.Context.Reader.MaxDoc);
                    for (int size = blocks.Next(); size > 0; size = blocks.Next())
                    {
                        blockValues ??= new long[blocks.Docs.Length];
                        singleValues.LongValues(size, blocks.Docs, blockValues, 0);
                        Span<long> values = blockValues.AsSpan(0, size);
                        foreach (ref long value in values)
                        {
                            value = MapDocValue(value);
                        }

                        counter.AddSingleValued(values);
                    }

                    continue;
                }

                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
                {
                    if (singleValues.AdvanceExact(doc))
                    {
                        counter.AddSingleValued(MapDocValue(singleValues.LongValue));
                    }
                    else
                    {
                        missingCount++;
                    }

                    doc = it.NextDoc();
                }
            }
        }
        else
        {
            for (int i = 0; i < matchingDocs.Count; i++)
            {
                DocIdSetIterator it = CreateIterator(matchingDocs[i]);
                if (it == null)
                {
                    continue;
                }

                SortedNumericDocValues multiValues = multiValuedDocVals[i];

                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
                {
                    if (multiValues.AdvanceExact(doc))
                    {
                        int limit = multiValues.DocValueCount;
                        // optimize single-value case
                        if (limit == 1)
                        {
                            counter.AddSingleValued(MapDocValue(multiValues.NextValue()));
                            totCount++;
                        }
                        else
                        {
                            counter.StartMultiValuedDoc();
                            long previous = 0;
                            for (int j = 0; j < limit; j++)
                            {
                                long val = MapDocValue(multiValues.NextValue());
                                if (j == 0 || val != previous)
                                {
                                    counter.AddMultiValued(val);
                                    previous = val;
                                }
                            }

                            if (counter.EndMultiValuedDoc())
                            {
                                totCount++;
                            }
                        }
                    }

                    doc = it.NextDoc();
                }
            }
        }

        missingCount += counter.Finish();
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
        LabelAndValue[] labelValues = new LabelAndValue[ranges.Length];
        if (counts == null)
        {
            for (int i = 0; i < ranges.Length; i++)
            {
                labelValues[i] = new LabelAndValue(ranges[i].Label, 0);
            }
        }
        else
        {
            for (int i = 0; i < ranges.Length; i++)
            {
                labelValues[i] = new LabelAndValue(ranges[i].Label, counts[i]);
            }
        }

        return new FacetResult(dim, path, totCount, labelValues, labelValues.Length);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        ValidateDimAndPathForGetChildren(dim, path);

        if (counts == null)
        {
            if (Asserts.Enabled && !(totCount == 0))
                throw new InvalidOperationException("totCount==0");
            return new FacetResult(dim, path, totCount, new LabelAndValue[0], 0);
        }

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

                e.label = ranges[i].Label;
                e.count = counts[i];
                e = pq.InsertWithOverflow(e);
            }
        }

        LabelAndValue[] results = new LabelAndValue[pq.Count];
        while (pq.Count != 0)
        {
            Entry entry = pq.Pop();
            results[pq.Count] = new LabelAndValue(entry.label, entry.count);
        }

        return new FacetResult(dim, path, totCount, results, childCount);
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
        b.Append("RangeFacetCounts totCount=");
        b.Append(totCount);
        b.Append(":\n");
        for (int i = 0; i < ranges.Length; i++)
        {
            b.Append("  ");
            b.Append(ranges[i].Label);
            b.Append(" -> count=");
            b.Append(counts != null ? counts[i] : 0);
            b.Append('\n');
        }

        return b.ToString();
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

    /// <summary>
    /// Reusable entry to hold range label and int count.
    /// </summary>
    private sealed class Entry
    {
        internal int count;
        internal string label;
    }
}

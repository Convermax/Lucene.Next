using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Ranges;

/// <summary>
/// <para>
/// <see cref="Facets"/> implementation that computes counts for dynamic double ranges. Use this for
/// dimensions that change in real-time (e.g. a relative time based dimension like "Past day", "Past
/// 2 days", etc.) or that change for each request (e.g. distance from the user's location, "&lt; 1
/// km", "&lt; 2 km", etc.).
/// </para>
/// <para>
/// If you have indexed your field using <see cref="FloatDocValuesField"/>, then you should use a
/// DoubleValuesSource generated from <see cref="DoubleValuesSource.FromFloatField(string)"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DoubleRangeFacetCounts : RangeFacetCounts
{
    /// <summary>
    /// <para>
    /// Create <c>RangeFacetCounts</c>, using double value from the specified field. The field may be
    /// single-valued (<see cref="NumericDocValues"/>) or multi-valued (<see cref="SortedNumericDocValues"/>), and
    /// will be interpreted as containing double values.
    /// </para>
    /// <para>
    /// N.B This assumes that the field was indexed with <see cref="Lucene.Documents.DoubleDocValuesField"/>. For float-valued fields, use <see cref="DoubleRangeFacetCounts(string, DoubleValuesSource, FacetsCollector, DoubleRange[])"/> or <see cref="DoubleRangeFacetCounts(string, MultiDoubleValuesSource, FacetsCollector, DoubleRange[])"/>
    /// </para>
    /// <para>
    /// TODO: Extend multi-valued support to fields that have been indexed as float values
    /// </para>
    /// </summary>
    public DoubleRangeFacetCounts(string field, FacetsCollector hits, params DoubleRange[] ranges) : this(field, (DoubleValuesSource)null, hits, ranges)
    {
    }

    /// <summary>
    /// <para>
    /// Create <c>RangeFacetCounts</c>, using the provided <see cref="DoubleValuesSource"/> if non-null. If
    /// <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used.
    /// </para>
    /// <para>
    /// N.B If relying on the provided <c>field</c>, see javadoc notes associated with <see cref="DoubleRangeFacetCounts(string, FacetsCollector, DoubleRange[])"/> for assumptions on how the
    /// field is indexed.
    /// </para>
    /// </summary>
    public DoubleRangeFacetCounts(string field, DoubleValuesSource valueSource, FacetsCollector hits, params DoubleRange[] ranges) : this(field, valueSource, hits, null, ranges)
    {
    }

    /// <summary>
    /// <para>
    /// Create <c>RangeFacetCounts</c>, using the provided <see cref="MultiDoubleValuesSource"/> if
    /// non-null. If <c>valuesSource</c> is null, doc values from the provided <c>field</c> will be
    /// used.
    /// </para>
    /// <para>
    /// N.B If relying on the provided <c>field</c>, see javadoc notes associated with <see cref="DoubleRangeFacetCounts(string, FacetsCollector, DoubleRange[])"/> for assumptions on how the
    /// field is indexed.
    /// </para>
    /// </summary>
    public DoubleRangeFacetCounts(string field, MultiDoubleValuesSource valuesSource, FacetsCollector hits, params DoubleRange[] ranges) : this(field, valuesSource, hits, null, ranges)
    {
    }

    /// <summary>
    /// <para>
    /// Create <c>RangeFacetCounts</c>, using the provided <see cref="DoubleValuesSource"/> if non-null. If
    /// <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used. Use the
    /// provided <c>Query</c> as a fastmatch: only documents matching the query are checked for the
    /// matching ranges.
    /// </para>
    /// <para>
    /// N.B If relying on the provided <c>field</c>, see javadoc notes associated with <see cref="DoubleRangeFacetCounts(string, FacetsCollector, DoubleRange[])"/> for assumptions on how the
    /// field is indexed.
    /// </para>
    /// </summary>
    public DoubleRangeFacetCounts(string field, DoubleValuesSource valueSource, FacetsCollector hits, Query fastMatchQuery, params DoubleRange[] ranges) : base(field, ranges, fastMatchQuery)
    {
        // use the provided valueSource if non-null, otherwise use the doc values associated with the
        // field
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
    /// <para>
    /// Create <c>RangeFacetCounts</c>, using the provided <see cref="MultiDoubleValuesSource"/> if
    /// non-null. If <c>valuesSource</c> is null, doc values from the provided <c>field</c> will be
    /// used. Use the provided <c>Query</c> as a fastmatch: only documents matching the query are
    /// checked for the matching ranges.
    /// </para>
    /// <para>
    /// N.B If relying on the provided <c>field</c>, see javadoc notes associated with <see cref="DoubleRangeFacetCounts(string, FacetsCollector, DoubleRange[])"/> for assumptions on how the
    /// field is indexed.
    /// </para>
    /// </summary>
    public DoubleRangeFacetCounts(string field, MultiDoubleValuesSource valuesSource, FacetsCollector hits, Query fastMatchQuery, params DoubleRange[] ranges) : base(field, ranges, fastMatchQuery)
    {
        // use the provided valueSource if non-null, otherwise use the doc values associated with the
        // field
        if (valuesSource != null)
        {
            DoubleValuesSource singleValues = MultiDoubleValuesSource.UnwrapSingleton(valuesSource);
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
    /// Counts from the provided valueSource.
    /// </summary>
    private void Count(DoubleValuesSource valueSource, IList<MatchingDocs> matchingDocs)
    {
        LongRangeCounter counter = null;
        int missingCount = 0;
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            DocIdSetIterator it = CreateIterator(hits);
            if (it == null)
            {
                continue;
            }

            if (counter == null)
            {
                counter = SetupCounter();
            }

            DoubleValues fv = valueSource.GetValues(hits.Context, null);
            totCount += hits.TotalHits;

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (fv.AdvanceExact(doc))
                {
                    counter.AddSingleValued(NumericUtils.DoubleToSortableLong(fv.DoubleValue()));
                }
                else
                {
                    missingCount++;
                }

                doc = it.NextDoc();
            }
        }

        if (counter != null)
        {
            missingCount += counter.Finish();
            totCount -= missingCount;
        }
    }

    /// <summary>
    /// Counts from the provided valueSource.
    /// </summary>
    private void Count(MultiDoubleValuesSource valueSource, IList<MatchingDocs> matchingDocs)
    {
        LongRangeCounter counter = null; // LongRangeCounter.create(longRanges, counts);
        int missingCount = 0;
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            DocIdSetIterator it = CreateIterator(hits);
            if (it == null)
            {
                continue;
            }

            if (counter == null)
            {
                counter = SetupCounter();
            }

            MultiDoubleValues multiValues = valueSource.GetValues(hits.Context);

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (multiValues.AdvanceExact(doc))
                {
                    long limit = multiValues.ValueCount;
                    // optimize single-valued case:
                    if (limit == 1)
                    {
                        counter.AddSingleValued(NumericUtils.DoubleToSortableLong(multiValues.NextValue()));
                        totCount++;
                    }
                    else
                    {
                        counter.StartMultiValuedDoc();
                        long previous = 0;
                        for (int i = 0; i < limit; i++)
                        {
                            long val = NumericUtils.DoubleToSortableLong(multiValues.NextValue());
                            if (i == 0 || val != previous)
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

        if (counter != null)
        {
            missingCount += counter.Finish();
            totCount -= missingCount;
        }
    }

    /// <summary>
    /// Create long ranges from the double ranges.
    /// </summary>
    protected override LongRange[] LongRanges
    {
        get
        {
            DoubleRange[] ranges = (DoubleRange[])this.ranges;
            LongRange[] longRanges = new LongRange[ranges.Length];
            for (int i = 0; i < ranges.Length; i++)
            {
                DoubleRange range = ranges[i];
                longRanges[i] = new LongRange(range.Label, NumericUtils.DoubleToSortableLong(range.Min), true, NumericUtils.DoubleToSortableLong(range.Max), true);
            }

            return longRanges;
        }
    }

    protected override long MapDocValue(long l)
    {
        return NumericUtils.SortableDoubleBits(l);
    }
}

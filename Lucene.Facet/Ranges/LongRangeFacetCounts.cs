using Lucene.Index;
using Lucene.Search;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Ranges;

/// <summary>
/// <see cref="Facets"/> implementation that computes counts for dynamic long ranges. Use this for
/// dimensions that change in real-time (e.g. a relative time based dimension like "Past day", "Past
/// 2 days", etc.) or that change for each request (e.g. distance from the user's location, "&lt; 1
/// km", "&lt; 2 km", etc.).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LongRangeFacetCounts : RangeFacetCounts
{
    /// <summary>
    /// Create <c>LongRangeFacetCounts</c> using long values from the specified field. The field may
    /// be single-valued (<see cref="NumericDocValues"/>) or multi-valued (<see cref="SortedNumericDocValues"/>),
    /// and will be interpreted as containing long values.
    /// </summary>
    public LongRangeFacetCounts(string field, FacetsCollector hits, params LongRange[] ranges) : this(field, (LongValuesSource)null, hits, ranges)
    {
    }

    /// <summary>
    /// Create <c>LongRangeFacetCounts</c>, using the provided <see cref="LongValuesSource"/> if non-null.
    /// If <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used.
    /// </summary>
    public LongRangeFacetCounts(string field, LongValuesSource valueSource, FacetsCollector hits, params LongRange[] ranges) : this(field, valueSource, hits, null, ranges)
    {
    }

    /// <summary>
    /// Create <c>LongRangeFacetCounts</c>, using the provided <see cref="MultiLongValuesSource"/> if
    /// non-null. If <c>valuesSource</c> is null, doc values from the provided <c>field</c> will be
    /// used.
    /// </summary>
    public LongRangeFacetCounts(string field, MultiLongValuesSource valuesSource, FacetsCollector hits, params LongRange[] ranges) : this(field, valuesSource, hits, null, ranges)
    {
    }

    /// <summary>
    /// Create <c>LongRangeFacetCounts</c>, using the provided <see cref="LongValuesSource"/> if non-null.
    /// If <c>valueSource</c> is null, doc values from the provided <c>field</c> will be used. Use
    /// the provided <c>Query</c> as a fastmatch: only documents passing the filter are checked for
    /// the matching ranges, which is helpful when the provided <see cref="LongValuesSource"/> is costly
    /// per-document, such as a geo distance.
    /// </summary>
    public LongRangeFacetCounts(string field, LongValuesSource valueSource, FacetsCollector hits, Query fastMatchQuery, params LongRange[] ranges) : base(field, ranges, fastMatchQuery)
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
    /// Create <c>LongRangeFacetCounts</c>, using the provided <see cref="MultiLongValuesSource"/> if
    /// non-null. If <c>valuesSource</c> is null, doc values from the provided <c>field</c> will be
    /// used. Use the provided <c>Query</c> as a fastmatch: only documents passing the filter are
    /// checked for the matching ranges, which is helpful when the provided <see cref="LongValuesSource"/> is
    /// costly per-document, such as a geo distance.
    /// </summary>
    public LongRangeFacetCounts(string field, MultiLongValuesSource valuesSource, FacetsCollector hits, Query fastMatchQuery, params LongRange[] ranges) : base(field, ranges, fastMatchQuery)
    {
        // use the provided valueSource if non-null, otherwise use the doc values associated with the
        // field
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
    /// Counts from the provided valueSource.
    /// </summary>
    private void Count(LongValuesSource valueSource, IList<MatchingDocs> matchingDocs)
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

            LongValues fv = valueSource.GetValues(hits.Context, null);
            totCount += hits.TotalHits;

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (fv.AdvanceExact(doc))
                {
                    counter.AddSingleValued(fv.LongValue());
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
    private void Count(MultiLongValuesSource valueSource, IList<MatchingDocs> matchingDocs)
    {
        LongRangeCounter counter = null;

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

            MultiLongValues multiValues = valueSource.GetValues(hits.Context);

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs;)
            {
                // Skip missing docs:
                if (multiValues.AdvanceExact(doc))
                {
                    long limit = multiValues.ValueCount;
                    // optimize single-valued case:
                    if (limit == 1)
                    {
                        counter.AddSingleValued(multiValues.NextValue());
                        totCount++;
                    }
                    else
                    {
                        counter.StartMultiValuedDoc();
                        long previous = 0;
                        for (int i = 0; i < limit; i++)
                        {
                            long val = multiValues.NextValue();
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
            int missingCount = counter.Finish();
            totCount -= missingCount;
        }
    }

    protected override LongRange[] LongRanges => (LongRange[])this.ranges;
}

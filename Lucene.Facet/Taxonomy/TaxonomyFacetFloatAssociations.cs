using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Aggregates float values associated with facet fields. Supports two different approaches:
///
/// <list type="number">
/// <item><description>Fields can be indexed with <see cref="FloatAssociationFacetField"/>, associating weights with
///       facet values at indexing time.</description></item>
/// <item><description>Fields can be indexed with <see cref="FacetField"/> and a <see cref="DoubleValuesSource"/> can
///       dynamically supply a weight from each doc. With this approach, the document's weight gets
///       contributed to each facet value associated with the doc.</description></item>
/// </list>
///
/// Aggregation logic is supplied by the provided <see cref="FloatAssociationFacetField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TaxonomyFacetFloatAssociations : FloatTaxonomyFacets
{
    /// <summary>
    /// Create <c>TaxonomyFacetFloatAssociations</c> against the default index field.
    /// </summary>
    public TaxonomyFacetFloatAssociations(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction) : this(FacetsConfig.DefaultIndexFieldName, taxoReader, config, fc, aggregationFunction)
    {
    }

    /// <summary>
    /// Create <c>TaxonomyFacetFloatAssociations</c> against the default index field. Sources values
    /// from the provided <c>valuesSource</c>.
    /// </summary>
    public TaxonomyFacetFloatAssociations(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction, DoubleValuesSource valuesSource) : this(FacetsConfig.DefaultIndexFieldName, taxoReader, config, fc, aggregationFunction, valuesSource)
    {
    }

    /// <summary>
    /// Create <c>TaxonomyFacetFloatAssociations</c> against the specified index field.
    /// </summary>
    public TaxonomyFacetFloatAssociations(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction) : base(indexFieldName, taxoReader, aggregationFunction, config, fc)
    {
        AggregateValues(aggregationFunction, fc.GetMatchingDocs());
    }

    /// <summary>
    /// Create <c>TaxonomyFacetFloatAssociations</c> against the specified index field. Sources values
    /// from the provided <c>valuesSource</c>.
    /// </summary>
    public TaxonomyFacetFloatAssociations(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction, DoubleValuesSource valuesSource) : base(indexFieldName, taxoReader, aggregationFunction, config, fc)
    {
        AggregateValues(aggregationFunction, fc.GetMatchingDocs(), fc.KeepScores, valuesSource);
    }

    private static DoubleValues Scores(MatchingDocs hits)
    {
        return new AnonymousDoubleValues(hits);
    }

    private sealed class AnonymousDoubleValues(MatchingDocs hits) : DoubleValues
    {
        internal int index = -1;

        public override double DoubleValue()
        {
            return hits.Scores[index];
        }

        public override bool AdvanceExact(int doc)
        {
            index = doc;
            return true;
        }
    }

    /// <summary>
    /// Aggregate using the provided <c>DoubleValuesSource</c>.
    /// </summary>
    private void AggregateValues(AssociationAggregationFunction aggregationFunction, IList<MatchingDocs> matchingDocs, bool keepScores, DoubleValuesSource valueSource)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            InitializeValueCounters();

            SortedNumericDocValues ordinalValues = DocValues.GetSortedNumeric(hits.Context.Reader, indexFieldName);
            DoubleValues scores = keepScores ? Scores(hits) : null;
            DoubleValues functionValues = valueSource.GetValues(hits.Context, scores);
            DocIdSetIterator it = ConjunctionUtils.IntersectIterators(ListUtils.Of(hits.Bits.GetIterator(), ordinalValues));

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
            {
                if (functionValues.AdvanceExact(doc))
                {
                    float value = (float)functionValues.DoubleValue();
                    int ordinalCount = ordinalValues.DocValueCount;
                    for (int i = 0; i < ordinalCount; i++)
                    {
                        int ord = (int)ordinalValues.NextValue();
                        float currentValue = GetValue(ord);
                        float newValue = aggregationFunction.Aggregate(currentValue, value);
                        SetValue(ord, newValue);
                        SetCount(ord, GetCount(ord) + 1);
                    }
                }
            }
        }

        // Hierarchical dimensions are supported when using a value source, so we need to rollup:
        Rollup();
    }

    /// <summary>
    /// Aggregate from indexed association values.
    /// </summary>
    private void AggregateValues(AssociationAggregationFunction aggregationFunction, IList<MatchingDocs> matchingDocs)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            InitializeValueCounters();

            BinaryDocValues dv = DocValues.GetBinary(hits.Context.Reader, indexFieldName);
            DocIdSetIterator it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), dv));

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
            {
                BytesRef bytesRef = dv.BinaryValue;
                byte[] bytes = bytesRef.Bytes;
                int end = bytesRef.Offset + bytesRef.Length;
                int offset = bytesRef.Offset;
                while (offset < end)
                {
                    int ord = (int)BitUtil.VhBeInt.Get(bytes, offset);
                    offset += 4;
                    float value = (float)BitUtil.VhBeFloat.Get(bytes, offset);
                    offset += 4;
                    float currentValue = GetValue(ord);
                    float newValue = aggregationFunction.Aggregate(currentValue, value);
                    SetValue(ord, newValue);
                    SetCount(ord, GetCount(ord) + 1);
                }
            }
        }
    }
}

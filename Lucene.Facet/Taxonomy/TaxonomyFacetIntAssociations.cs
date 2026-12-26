using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Aggregates int values previously indexed with <see cref="IntAssociationFacetField"/>, assuming the
/// default encoding. The aggregation function is defined by a provided <see cref="AssociationAggregationFunction"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TaxonomyFacetIntAssociations : IntTaxonomyFacets
{
    /// <summary>
    /// Create <c>TaxonomyFacetIntAssociations</c> against the default index field.
    /// </summary>
    public TaxonomyFacetIntAssociations(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction) : this(FacetsConfig.DefaultIndexFieldName, taxoReader, config, fc, aggregationFunction)
    {
    }

    /// <summary>
    /// Create <c>TaxonomyFacetIntAssociations</c> against the specified index field.
    /// </summary>
    public TaxonomyFacetIntAssociations(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc, AssociationAggregationFunction aggregationFunction) : base(indexFieldName, taxoReader, config, aggregationFunction, fc)
    {
        AggregateValues(aggregationFunction, fc.GetMatchingDocs());
    }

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
            DocIdSetIterator it = ConjunctionUtils.IntersectIterators(ListUtils.Of(hits.Bits.GetIterator(), dv));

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
                    int value = (int)BitUtil.VhBeInt.Get(bytes, offset);
                    offset += 4;
                    // TODO: Can we optimize the null check in setValue? See LUCENE-10373.
                    int currentValue = GetValue(ord);
                    int newValue = aggregationFunction.Aggregate(currentValue, value);
                    SetValue(ord, newValue);
                    SetCount(ord, GetCount(ord) + 1);
                }
            }
        }
    }
}

using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Computes facets counts, assuming the default encoding into DocValues was used.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FastTaxonomyFacetCounts : TaxonomyFacets
{
    /// <summary>
    /// Create <c>FastTaxonomyFacetCounts</c>, which also counts all facet labels.
    /// </summary>
    public FastTaxonomyFacetCounts(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc) : this(FacetsConfig.DefaultIndexFieldName, taxoReader, config, fc)
    {
    }

    /// <summary>
    /// Create <c>FastTaxonomyFacetCounts</c>, using the specified <c>indexFieldName</c> for
    /// ordinals. Use this if you had set <see cref="FacetsConfig.SetIndexFieldName"/> to change the index
    /// field name for certain dimensions.
    /// </summary>
    public FastTaxonomyFacetCounts(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc) : base(indexFieldName, taxoReader, config, fc)
    {
        Count(fc.GetMatchingDocs());
    }

    /// <summary>
    /// Create <c>FastTaxonomyFacetCounts</c>, using the specified <c>indexFieldName</c> for
    /// ordinals, and counting all non-deleted documents in the index. This is the same result as
    /// searching on <see cref="MatchAllDocsQuery"/>, but faster
    /// </summary>
    public FastTaxonomyFacetCounts(string indexFieldName, IndexReader reader, TaxonomyReader taxoReader, FacetsConfig config) : base(indexFieldName, taxoReader, config, null)
    {
        CountAll(reader);
    }

    private void Count(IList<MatchingDocs> matchingDocs)
    {
        foreach (MatchingDocs hits in matchingDocs)
        {
            if (hits.TotalHits == 0)
            {
                continue;
            }

            SortedNumericDocValues multiValued = hits.Context.Reader.GetSortedNumericDocValues(indexFieldName);
            if (multiValued == null)
            {
                continue;
            }

            InitializeValueCounters();

            NumericDocValues singleValued = DocValues.UnwrapSingleton(multiValued);
            if (counts != null && new DocBlocks(hits.Bits.GetIterator(), hits.Context.Reader.MaxDoc).TryCount(singleValued, multiValued, counts))
            {
                continue;
            }

            DocIdSetIterator valuesIt = singleValued != null ? singleValued : multiValued;
            DocIdSetIterator it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), valuesIt));

            if (singleValued != null)
            {
                if (counts != null)
                {
                    while (it.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        counts[(int)singleValued.LongValue]++;
                    }
                }
                else
                {
                    while (it.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        sparseCounts.AddTo((int)singleValued.LongValue, 1);
                    }
                }
            }
            else
            {
                if (counts != null)
                {
                    while (it.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        for (int i = 0; i < multiValued.DocValueCount; i++)
                        {
                            counts[(int)multiValued.NextValue()]++;
                        }
                    }
                }
                else
                {
                    while (it.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        for (int i = 0; i < multiValued.DocValueCount; i++)
                        {
                            sparseCounts.AddTo((int)multiValued.NextValue(), 1);
                        }
                    }
                }
            }
        }

        Rollup();
    }

    private void CountAll(IndexReader reader)
    {
        foreach (LeafReaderContext context in reader.Leaves)
        {
            SortedNumericDocValues multiValued = context.Reader.GetSortedNumericDocValues(indexFieldName);
            if (multiValued == null)
            {
                continue;
            }

            InitializeValueCounters();
            if (Asserts.Enabled && !(counts != null))
                throw new InvalidOperationException("counts!=null");

            IBits liveDocs = context.Reader.LiveDocs;

            NumericDocValues singleValued = DocValues.UnwrapSingleton(multiValued);
            if (liveDocs == null && new DocBlocks(DocIdSetIterator.All(context.Reader.MaxDoc), context.Reader.MaxDoc).TryCount(singleValued, multiValued, counts))
            {
                continue;
            }

            if (singleValued != null)
            {
                if (liveDocs == null)
                {
                    for (int doc = singleValued.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValued.NextDoc())
                    {
                        counts[(int)singleValued.LongValue]++;
                    }
                }
                else
                {
                    for (int doc = singleValued.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValued.NextDoc())
                    {
                        if (liveDocs.Get(doc) == false)
                        {
                            continue;
                        }

                        counts[(int)singleValued.LongValue]++;
                    }
                }
            }
            else
            {
                if (liveDocs == null)
                {
                    for (int doc = multiValued.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValued.NextDoc())
                    {
                        for (int i = 0; i < multiValued.DocValueCount; i++)
                        {
                            counts[(int)multiValued.NextValue()]++;
                        }
                    }
                }
                else
                {
                    for (int doc = multiValued.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValued.NextDoc())
                    {
                        if (liveDocs.Get(doc) == false)
                        {
                            continue;
                        }

                        for (int i = 0; i < multiValued.DocValueCount; i++)
                        {
                            counts[(int)multiValued.NextValue()]++;
                        }
                    }
                }
            }
        }

        Rollup();
    }
}

using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// Returns the counts for each given <see cref="FacetSet"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class MatchingFacetSetsCounts : FacetCountsWithFilterQuery
{
    private readonly FacetSetMatcher[] facetSetMatchers;
    private readonly int[] counts;
    private readonly string field;
    private readonly IFacetSetDecoder facetSetDecoder;
    private readonly int totCount;

    /// <summary>
    /// Constructs a new instance of matching facet set counts which calculates the counts for each
    /// given facet set matcher.
    /// </summary>
    public MatchingFacetSetsCounts(string field, FacetsCollector hits, IFacetSetDecoder facetSetDecoder, params FacetSetMatcher[] facetSetMatchers) : this(field, hits, facetSetDecoder, null, facetSetMatchers)
    {
    }

    /// <summary>
    /// Constructs a new instance of matching facet set counts which calculates the counts for each
    /// given facet set matcher. If <c>fastMatchQuery</c> is not <c>null</c>, then only documents
    /// which are matched by it will be counted.
    /// </summary>
    public MatchingFacetSetsCounts(string field, FacetsCollector hits, IFacetSetDecoder facetSetDecoder, Query fastMatchQuery, params FacetSetMatcher[] facetSetMatchers) : base(fastMatchQuery)
    {
        if (facetSetMatchers == null || facetSetMatchers.Length == 0)
        {
            throw new ArgumentException("facetSetMatchers cannot be null or empty");
        }

        if (AreFacetSetMatcherDimensionsInconsistent(facetSetMatchers))
        {
            throw new ArgumentException("All facet set matchers must be the same dimensionality");
        }

        this.field = field;
        this.facetSetDecoder = facetSetDecoder;
        this.facetSetMatchers = facetSetMatchers;
        this.counts = new int[facetSetMatchers.Length];
        this.totCount = Count(field, hits.GetMatchingDocs());
    }

    /// <summary>
    /// Counts from the provided field.
    /// </summary>
    private int Count(string field, IList<FacetsCollector.MatchingDocs> matchingDocs)
    {
        int totCount = 0;
        foreach (FacetsCollector.MatchingDocs hits in matchingDocs)
        {
            BinaryDocValues binaryDocValues = DocValues.GetBinary(hits.Context.Reader, field);
            DocIdSetIterator it = CreateIterator(hits, binaryDocValues);
            if (it == null)
            {
                continue;
            }

            long[] dimValues = null; // dimension values buffer
            int expectedNumDims = -1;
            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
            {
                bool shouldCountDoc = false;
                BytesRef bytesRef = binaryDocValues.BinaryValue;
                byte[] packedValue = bytesRef.Bytes;
                int numDims = IntPoint.DecodeDimension(packedValue, 0);
                if (expectedNumDims == -1)
                {
                    expectedNumDims = numDims;
                    dimValues = new long[numDims];
                }
                else
                {
                    // Verify that the number of indexed dimensions for all matching documents is the same
                    // (since we cannot verify that at indexing time).
                    if (Asserts.Enabled && !(numDims == expectedNumDims))
                        throw new InvalidOperationException("Expected (" + expectedNumDims + ") dimensions, found (" + numDims + ") for doc (" + doc + ")");
                }

                for (int start = sizeof(int); start < bytesRef.Length;)
                {
                    start += facetSetDecoder.Decode(bytesRef, start, dimValues);
                    for (int j = 0; j < facetSetMatchers.Length; j++)
                    { // for each facet set matcher
                        if (facetSetMatchers[j].Matches(dimValues))
                        {
                            counts[j]++;
                            shouldCountDoc = true;
                        }
                    }
                }

                if (shouldCountDoc)
                {
                    totCount++;
                }
            }
        }

        return totCount;
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        if (field.Equals(dim) == false)
        {
            throw new ArgumentException("invalid dim \"" + dim + "\"; should be \"" + field + "\"");
        }

        if (path != null && path.Length != 0)
        {
            throw new ArgumentException("path.length should be 0");
        }

        LabelAndValue[] labelValues = new LabelAndValue[counts.Length];
        for (int i = 0; i < counts.Length; i++)
        {
            labelValues[i] = new LabelAndValue(facetSetMatchers[i].Label, counts[i]);
        }

        return new FacetResult(dim, path, totCount, labelValues, labelValues.Length);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);

        topN = Math.Min(topN, counts.Length);

        PriorityQueue<Entry> pq = PriorityQueue<Entry>.UsingLessThan(topN, () => new Entry("", 0), (a, b) => Compare(a.count, b.count, a.label, b.label) < 0);

        int childCount = 0;
        Entry reuse = pq.Top;
        for (int i = 0; i < counts.Length; i++)
        {
            int count = counts[i];
            if (count > 0)
            {
                childCount++;
                string label = facetSetMatchers[i].Label;
                if (Compare(reuse.count, count, reuse.label, label) < 0)
                {
                    reuse.label = label;
                    reuse.count = count;
                    reuse = pq.UpdateTop();
                }
            }
        }

        // Pop off any sentinel values in the case that we had fewer child labels with non-zero
        // counts than the requested top-n:
        while (childCount < pq.Count)
        {
            pq.Pop();
        }

        LabelAndValue[] labelValues = new LabelAndValue[Math.Min(topN, childCount)];
        for (int i = pq.Count - 1; i >= 0; i--)
        {
            Entry e = pq.Pop();
            labelValues[i] = new LabelAndValue(e.label, e.count);
        }

        return new FacetResult(dim, path, totCount, labelValues, childCount);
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

    private static bool AreFacetSetMatcherDimensionsInconsistent(FacetSetMatcher[] facetSetMatchers)
    {
        int dims = facetSetMatchers[0].Dims;
        return facetSetMatchers.Any(facetSetMatcher => facetSetMatcher.Dims != dims);
    }

    private static int Compare(int count1, int count2, string label1, string label2)
    {
        int cmp = count1.CompareTo(count2);
        if (cmp == 0)
        {
            cmp = string.CompareOrdinal(label2, label1);
        }

        return cmp;
    }

    private sealed class Entry
    {
        internal string label;
        internal int count;

        internal Entry(string label, int count)
        {
            this.label = label;
            this.count = count;
        }
    }
}

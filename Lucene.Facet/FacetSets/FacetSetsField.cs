using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="BinaryDocValuesField"/> which encodes a list of <see cref="FacetSet">facet sets</see>. The encoding
/// scheme consists of a packed <c>byte[]</c> where the first value denotes the number of dimensions
/// in all the sets, followed by each set's values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FacetSetsField : BinaryDocValuesField
{
    /// <summary>
    /// Create a new FacetSets field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="facetSets">the <see cref="FacetSet">facet sets</see> to index in that field. All must have the same
    ///     number of dimensions</param>
    /// <exception cref="ArgumentException">if the field name is null or the given facet sets are invalid</exception>
    public static FacetSetsField Create(string name, params FacetSet[] facetSets)
    {
        if (facetSets == null || facetSets.Length == 0)
        {
            throw new ArgumentException("FacetSets cannot be null or empty!");
        }

        return new FacetSetsField(name, ToPackedValues(facetSets));
    }

    private FacetSetsField(string name, BytesRef value) : base(name, value)
    {
    }

    private static BytesRef ToPackedValues(params FacetSet[] facetSets)
    {
        int numDims = facetSets[0].Dims;
        Type expectedClass = facetSets[0].GetType();
        byte[] buf = new byte[sizeof(int) + facetSets[0].SizePackedBytes() * facetSets.Length];
        IntPoint.EncodeDimension(numDims, buf, 0);
        int offset = sizeof(int);
        foreach (FacetSet facetSet in facetSets)
        {
            if (facetSet.Dims != numDims)
            {
                throw new ArgumentException("All FacetSets must have the same number of dimensions. Expected " + numDims + " found " + facetSet.Dims);
            }
            // It doesn't make sense to index facet sets of different types in the same field
            if (facetSet.GetType() != expectedClass)
            {
                throw new ArgumentException("All FacetSets must be the same type. Expected " + expectedClass + " found " + facetSet.GetType());
            }

            offset += facetSet.PackValues(buf, offset);
        }

        return new BytesRef(buf, 0, offset);
    }
}

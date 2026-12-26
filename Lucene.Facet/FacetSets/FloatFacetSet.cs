using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSet"/> which encodes float dimension values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FloatFacetSet : FacetSet
{
    /// <summary>
    /// The raw dimension values of this facet set.
    /// </summary>
    public readonly float[] Values;

    /// <summary>
    /// Constructs a new instance of a facet set which stores <c>float</c> dimension values.
    /// </summary>
    public FloatFacetSet(params float[] values) : base(ValidateValuesAndGetNumDims(values))
    {
        this.Values = values;
    }

    public override long[] GetComparableValues()
    {
        return Values.Select(x => (long)NumericUtils.FloatToSortableInt(x)).ToArray();
    }

    public override int PackValues(byte[] buf, int start)
    {
        for (int i = 0, offset = start; i < Values.Length; i++, offset += sizeof(float))
        {
            FloatPoint.EncodeDimension(Values[i], buf, offset);
        }

        return Values.Length * sizeof(float);
    }

    public override int SizePackedBytes()
    {
        return Dims * sizeof(float);
    }

    private static int ValidateValuesAndGetNumDims(params float[] values)
    {
        if (values == null || values.Length == 0)
        {
            throw new ArgumentException("values cannot be null or empty");
        }

        return values.Length;
    }
}

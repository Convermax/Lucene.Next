using Lucene.Documents;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSet"/> which encodes integer dimension values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IntFacetSet : FacetSet
{
    /// <summary>
    /// The raw dimension values of this facet set.
    /// </summary>
    public readonly int[] Values;

    /// <summary>
    /// Constructs a new instance of a facet set which stores <c>int</c> dimension values.
    /// </summary>
    public IntFacetSet(params int[] values) : base(ValidateValuesAndGetNumDims(values))
    {
        this.Values = values;
    }

    public override long[] GetComparableValues()
    {
        return Values.Select(x => (long)x).ToArray();
    }

    public override int PackValues(byte[] buf, int start)
    {
        for (int i = 0, offset = start; i < Values.Length; i++, offset += sizeof(int))
        {
            IntPoint.EncodeDimension(Values[i], buf, offset);
        }

        return Values.Length * sizeof(int);
    }

    public override int SizePackedBytes()
    {
        return Dims * sizeof(int);
    }

    private static int ValidateValuesAndGetNumDims(params int[] values)
    {
        if (values == null || values.Length == 0)
        {
            throw new ArgumentException("values cannot be null or empty");
        }

        return values.Length;
    }
}

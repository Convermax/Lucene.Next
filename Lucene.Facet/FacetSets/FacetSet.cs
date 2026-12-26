using Lucene.Documents;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// Holds a set of facet dimension values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FacetSet
{
    /// <summary>
    /// The number of dimension values in this set.
    /// </summary>
    public readonly int Dims;

    /// <summary>
    /// Constructs a new instance of a facet set with the given number of dimensions.
    /// </summary>
    protected FacetSet(int dims)
    {
        this.Dims = dims;
    }

    /// <summary>
    /// Returns the dimension values in this facet set as comparable longs.
    /// </summary>
    public abstract long[] GetComparableValues();

    /// <summary>
    /// Packs the dimension values into the given <c>byte[]</c> and returns the number of
    /// packed-values bytes. The default implementation packs the <see cref="GetComparableValues()">comparable values</see>, and you can override to implement your own scheme.
    /// </summary>
    public virtual int PackValues(byte[] buf, int start)
    {
        long[] comparableValues = GetComparableValues();
        for (int i = 0, offset = start; i < comparableValues.Length; i++, offset += sizeof(long))
        {
            LongPoint.EncodeDimension(comparableValues[i], buf, offset);
        }

        return comparableValues.Length * sizeof(long);
    }

    /// <summary>
    /// Returns the size of the packed values in this facet set. If the value is unknown in advance
    /// (e.g. if the values are compressed), this method can return an upper limit. The default
    /// implementations returns <c>dims * Long.BYTES</c> per the default implementation of <see cref="PackValues(byte[], int)"/>. You should override if you implement <see cref="PackValues(byte[], int)"/> differently.
    /// </summary>
    public virtual int SizePackedBytes()
    {
        return Dims * sizeof(long);
    }
}

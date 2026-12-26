using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// A functional interface for decoding facet set values into comparable `long` ones. You can use it
/// by e.g. implementing a static method with the same signature and then pass it as <c>YourClass::decode</c>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IFacetSetDecoder
{
    /// <summary>
    /// An implementation of <see cref="IFacetSetDecoder.Decode(BytesRef, int, long[])"/> for long/double
    /// dimension values which were encoded with <see cref="LongFacetSet"/> and <see cref="DoubleFacetSet"/>
    /// respectively.
    /// </summary>
    static int DecodeLongs(BytesRef bytesRef, int start, long[] dest)
    {
        LongPoint.Unpack(bytesRef, start, dest);
        return dest.Length * sizeof(long);
    }

    /// <summary>
    /// An implementation of <see cref="IFacetSetDecoder.Decode(BytesRef, int, long[])"/> for int/float
    /// dimension values which were encoded with <see cref="IntFacetSet"/> and <see cref="FloatFacetSet"/>
    /// respectively.
    /// </summary>
    static int DecodeInts(BytesRef bytesRef, int start, long[] dest)
    {
        for (int i = 0, offset = start; i < dest.Length; i++, offset += sizeof(int))
        {
            dest[i] = IntPoint.DecodeDimension(bytesRef.Bytes, offset);
        }

        return dest.Length * sizeof(int);
    }

    /// <summary>
    /// Decodes the facet set dimension values into the given destination buffer and returns the number
    /// of bytes read.
    /// </summary>
    int Decode(BytesRef bytesRef, int start, long[] dest);
}

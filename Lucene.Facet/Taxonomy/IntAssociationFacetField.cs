using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Add an instance of this to your <see cref="Document"/> to add a facet label associated with an int. Use
/// <see cref="TaxonomyFacetIntAssociations"/> to aggregate int values per facet label at search time.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IntAssociationFacetField : AssociationFacetField
{
    /// <summary>
    /// Creates this from <c>dim</c> and <c>path</c> and an int association
    /// </summary>
    public IntAssociationFacetField(int assoc, string dim, params string[] path) : base(IntToBytesRef(assoc), dim, path)
    {
    }

    /// <summary>
    /// Encodes an <c>int</c> as a 4-byte <see cref="BytesRef"/>, big-endian.
    /// </summary>
    public static BytesRef IntToBytesRef(int v)
    {
        byte[] bytes = new byte[4];
        // big-endian:
        BitUtil.VhBeInt.Set(bytes, 0, v);
        return new BytesRef(bytes);
    }

    /// <summary>
    /// Decodes a previously encoded <c>int</c>.
    /// </summary>
    public static int BytesRefToInt(BytesRef b)
    {
        return (int)BitUtil.VhBeInt.Get(b.Bytes, b.Offset);
    }

    public override string ToString()
    {
        return "IntAssociationFacetField(dim=" + Dim + " path=" + Arrays.ToString(Path) + " value=" + BytesRefToInt(Assoc) + ")";
    }
}

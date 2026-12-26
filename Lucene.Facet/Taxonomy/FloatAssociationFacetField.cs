using Lucene.Documents;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Add an instance of this to your <see cref="Document"/> to add a facet label associated with a float.
/// Use <see cref="TaxonomyFacetFloatAssociations"/> to aggregate float values per facet label at search
/// time.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FloatAssociationFacetField : AssociationFacetField
{
    /// <summary>
    /// Creates this from <c>dim</c> and <c>path</c> and a float association
    /// </summary>
    public FloatAssociationFacetField(float assoc, string dim, params string[] path) : base(FloatToBytesRef(assoc), dim, path)
    {
    }

    /// <summary>
    /// Encodes a <c>float</c> as a 4-byte <see cref="BytesRef"/>.
    /// </summary>
    public static BytesRef FloatToBytesRef(float v)
    {
        return IntAssociationFacetField.IntToBytesRef(FloatUtils.FloatToIntBits(v));
    }

    /// <summary>
    /// Decodes a previously encoded <c>float</c>.
    /// </summary>
    public static float BytesRefToFloat(BytesRef b)
    {
        return FloatUtils.IntBitsToFloat(IntAssociationFacetField.BytesRefToInt(b));
    }

    public override string ToString()
    {
        return "FloatAssociationFacetField(dim=" + Dim + " path=" + Arrays.ToString(Path) + " value=" + BytesRefToFloat(Assoc) + ")";
    }
}

using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Add an instance of this to your <see cref="Document"/> to add a facet label associated with an
/// arbitrary byte[]. This will require a custom <see cref="Facets"/> implementation at search time; see
/// <see cref="IntAssociationFacetField"/> and <see cref="FloatAssociationFacetField"/> to use existing <see cref="Facets"/> implementations.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AssociationFacetField : Field
{
    /// <summary>
    /// Indexed <see cref="FieldType"/>.
    /// </summary>
    public static readonly FieldType Type = new FieldType();

    static AssociationFacetField()
    {
        Type.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
        Type.Freeze();
    }

    /// <summary>
    /// Dimension for this field.
    /// </summary>
    public readonly string Dim;

    /// <summary>
    /// Facet path for this field.
    /// </summary>
    public readonly string[] Path;

    /// <summary>
    /// Associated value.
    /// </summary>
    public readonly BytesRef Assoc;

    /// <summary>
    /// Creates this from <c>dim</c> and <c>path</c> and an association
    /// </summary>
    public AssociationFacetField(BytesRef assoc, string dim, params string[] path) : base("dummy", Type)
    {
        FacetField.VerifyLabel(dim);
        foreach (string label in path)
        {
            FacetField.VerifyLabel(label);
        }

        this.Dim = dim;
        this.Assoc = assoc;
        if (path.Length == 0)
        {
            throw new ArgumentException("path must have at least one element");
        }

        this.Path = path;
    }

    public override string ToString()
    {
        return "AssociationFacetField(dim=" + Dim + " path=" + Arrays.ToString(Path) + " bytes=" + Assoc + ")";
    }
}

using Lucene.Documents;
using Lucene.Facet.Taxonomy;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Add an instance of this to your <see cref="Document"/> for every facet label.
/// </para>
/// <para>
/// <b>NOTE:</b> you must call <see cref="FacetsConfig.Build(Document)"/> before you add the document to
/// IndexWriter.
/// </para>
/// </summary>
public class FacetField : Field
{
    /// <summary>
    /// Field type used for storing facet values. Actual field type used for indexing is determined in
    /// <see cref="FacetsConfig.Build(ITaxonomyWriter, Document)"/>
    /// </summary>
    public static readonly FieldType Type = new FieldType();

    /// <summary>
    /// Dimension for this field.
    /// </summary>
    public readonly string Dim;

    /// <summary>
    /// Path for this field.
    /// </summary>
    public readonly string[] Path;

    /// <summary>
    /// Creates this from <c>dim</c> and <c>path</c>.
    /// </summary>
    public FacetField(string dim, params string[] path) : base("dummy", Type)
    {
        VerifyLabel(dim);
        foreach (string label in path)
        {
            VerifyLabel(label);
        }

        this.Dim = dim;
        if (path.Length == 0)
        {
            throw new ArgumentException("path must have at least one element");
        }

        this.Path = path;
    }

    public override string ToString()
    {
        return "FacetField(dim=" + Dim + " path=" + Arrays.ToString(Path) + ")";
    }

    /// <summary>
    /// Verifies the label is not null or empty string.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static void VerifyLabel(string label)
    {
        if (label == null || label.IsEmpty())
        {
            throw new ArgumentException("empty or null components not allowed; got: " + label);
        }
    }
}

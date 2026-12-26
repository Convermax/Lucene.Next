using Lucene.Documents;
using Lucene.Index;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// Add an instance of this to your Document for every facet label to be indexed via
/// SortedSetDocValues.
/// </summary>
public class SortedSetDocValuesFacetField : Field
{
    /// <summary>
    /// Indexed <see cref="FieldType"/>.
    /// </summary>
    public static readonly FieldType Type = new FieldType();

    static SortedSetDocValuesFacetField()
    {
        // NOTE: we don't actually use these index options, because this field is "processed" by
        // FacetsConfig.build()
        Type.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
        Type.Freeze();
    }

    /// <summary>
    /// Dimension.
    /// </summary>
    public readonly string Dim;

    /// <summary>
    /// Path.
    /// </summary>
    public readonly string[] Path;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SortedSetDocValuesFacetField(string dim, params string[] path) : base("dummy", Type)
    {
        foreach (string label in path)
        {
            FacetField.VerifyLabel(label);
        }

        FacetField.VerifyLabel(dim);
        if (path.Length == 0)
        {
            throw new ArgumentException("path must have at least one element");
        }

        this.Dim = dim;
        this.Path = path;
    }

    public override string ToString()
    {
        return "SortedSetDocValuesFacetField(dim=" + Dim + " path=" + FacetsConfig.PathToString(Path) + ")";
    }
}

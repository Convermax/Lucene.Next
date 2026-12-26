namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// This class holds constants used by the directory taxonomy implementations.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal abstract class Consts
{
    /// <summary>
    /// The name of the field containing the full path of a taxonomy document.
    /// </summary>
    internal static readonly string Full = "$full_path$";

    /// <summary>
    /// The name of the field containing the ordinal of the parent of a taxonomy document.
    /// </summary>
    internal static readonly string FieldParentOrdinalNdv = "$parent_ndv$";
}

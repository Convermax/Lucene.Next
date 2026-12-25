namespace Lucene.Store;

/// <summary>
/// <para>
/// Hints on the type of file being opened.
/// </para>
/// <para>
/// <b>NOTE</b>: There is no constant for metadata files, since metadata files should be opened
/// with <see cref="Directory.OpenChecksumInput(string)"/>, which doesn't take hints.
/// </para>
/// </summary>
public enum FileTypeHint
{
    /// <summary>
    /// The file contains indexes. It is small (~1% or less of the data size) and generally fits in the
    /// page cache.
    /// </summary>
    Index,
    /// <summary>
    /// The file contains field data.
    /// </summary>
    Data
}

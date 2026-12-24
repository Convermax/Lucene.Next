namespace Lucene.Store;
public enum FileTypeHint
{
    /// <summary>
    /// The file contains indexes. It is small (~1% or less of the data size) and generally fits in the
    /// page cache.
    /// </summary>
    INDEX,
    /// <summary>
    /// The file contains field data.
    /// </summary>
    DATA
}
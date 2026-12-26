using System.Text;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// Finds fragment boundaries: pluggable into <see cref="BaseFragmentsBuilder"/>
/// </summary>
public interface IBoundaryScanner
{
    /// <summary>
    /// Scan backward to find end offset.
    /// </summary>
    /// <param name="buffer">scanned object</param>
    /// <param name="start">start offset to begin</param>
    /// <returns>the found start offset</returns>
    int FindStartOffset(StringBuilder buffer, int start);

    /// <summary>
    /// Scan forward to find start offset.
    /// </summary>
    /// <param name="buffer">scanned object</param>
    /// <param name="start">start offset to begin</param>
    /// <returns>the found end offset</returns>
    int FindEndOffset(StringBuilder buffer, int start);
}

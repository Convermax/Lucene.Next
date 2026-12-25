using Lucene.Store;

namespace Lucene.Codecs.Lucene95;

/// <summary>
/// Implementors can return the IndexInput from which their values are read. For use by vector
/// quantizers.
/// </summary>
public interface IHasIndexSlice
{
    /// <summary>
    /// Returns an IndexInput from which to read this instance's values, or null if not available.
    /// </summary>
    IndexInput Slice { get; }
}

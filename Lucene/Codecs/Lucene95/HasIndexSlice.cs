using Lucene.Store;

namespace Lucene.Codecs.Lucene95;

public interface HasIndexSlice
{
    /// <summary>
    /// Returns an IndexInput from which to read this instance's values, or null if not available.
    /// </summary>
    IndexInput GetSlice();
}

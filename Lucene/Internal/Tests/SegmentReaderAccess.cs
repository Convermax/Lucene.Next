using Lucene.Index;

namespace Lucene.Internal.Tests;

public interface SegmentReaderAccess
{
    /// <summary>
    /// </summary>
    /// <returns>Returns the package-private {@code SegmentCoreReaders} associated with the segment
    ///     reader. We don't use the actual type anywhere, so just return it as an object, without
    ///     type.</returns>
    object GetCore(SegmentReader segmentReader);
}

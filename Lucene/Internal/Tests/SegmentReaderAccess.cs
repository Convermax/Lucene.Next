using Lucene.Index;

namespace Lucene.Internal.Tests;

/// <summary>
/// Access to <c>Lucene.Index.SegmentReader</c> internals exposed to the test framework.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface ISegmentReaderAccess
{
    /// <returns>Returns the package-private <c>SegmentCoreReaders</c> associated with the segment
    ///     reader. We don't use the actual type anywhere, so just return it as an object, without
    ///     type.</returns>
    object GetCore(SegmentReader segmentReader);
}

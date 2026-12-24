using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// </summary>
/// <returns>{@code true} if the object can be cached against a given leaf</returns>
public delegate bool SegmentCacheable(LeafReaderContext ctx);

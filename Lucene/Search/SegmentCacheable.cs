using Lucene.Index;

namespace Lucene.Search;

/// <returns><c>true</c> if the object can be cached against a given leaf</returns>
public delegate bool SegmentCacheable(LeafReaderContext ctx);

using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A producer of <see cref="BitSet"/>s per segment.
/// </summary>
public interface IBitSetProducer
{
    /// <summary>
    /// Produce a <see cref="BitSet"/> matching the expected documents on the given segment. This may return
    /// <c>null</c> if no documents match.
    /// </summary>
    BitSet GetBitSet(LeafReaderContext context);
}

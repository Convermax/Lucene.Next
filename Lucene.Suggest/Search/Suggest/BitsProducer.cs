using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// A producer of <see cref="IBits"/> per segment.
/// </summary>
public abstract class BitsProducer
{
    /// <summary>
    /// Sole constructor, typically invoked by sub-classes.
    /// </summary>
    protected BitsProducer()
    {
    }

    /// <summary>
    /// Return <see cref="IBits"/> for the given leaf. The returned instance must be non-null and have a
    /// <see cref="IBits.Length">length</see> equal to <see cref="IndexReader.MaxDoc">maxDoc</see>.
    /// </summary>
    public abstract IBits GetBits(LeafReaderContext context);
}

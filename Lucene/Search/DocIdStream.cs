using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A stream of doc IDs. Doc IDs may be consumed at most once from a given stream. Use <c>Fork()</c> to get an independent stream over the same doc IDs.
/// </summary>
/// <remarks>
/// <para>See <c>LeafCollector.Collect(DocIdStream)</c></para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class DocIdStream
{
    /// <summary>
    /// Sole constructor, for invocation by sub classes.
    /// </summary>
    protected DocIdStream()
    {
    }

    /// <summary>
    /// Iterate over doc IDs contained in this stream in order, calling the given <c>IOIntConsumer</c>
    /// on them. This is a terminal operation.
    /// </summary>
    public virtual void ForEach(IOIntConsumer consumer)
    {
        ForEach(DocIdSetIterator.NO_MORE_DOCS, consumer);
    }

    /// <summary>
    /// Iterate over doc IDs contained in this doc ID stream up to the given <c>upTo</c> exclusive,
    /// calling the given <c>IOIntConsumer</c> on them. It is not possible to iterate these doc IDs
    /// again later on.
    /// </summary>
    public abstract void ForEach(int upTo, IOIntConsumer consumer);
    /// <summary>
    /// Count the number of entries in this stream. This is a terminal operation.
    /// </summary>
    public virtual int Count()
    {
        return Count(DocIdSetIterator.NO_MORE_DOCS);
    }

    // Note: it's abstract rather than having a default impl that delegates to #forEach because doing
    // so would defeat the purpose of collecting hits via a DocIdStream.
    /// <summary>
    /// Count the number of doc IDs in this stream that are below the given <c>upTo</c>. These doc IDs
    /// may not be consumed again later.
    /// </summary>
    public abstract int Count(int upTo);
    /// <summary>
    /// Copy some matching doc IDs into the provided array and return the number of copied elements. A
    /// return value of <c>0</c> indicates that there are no remaining doc IDs. The given array must
    /// not be empty.
    /// </summary>
    public virtual int IntoArray(int[] array)
    {
        return IntoArray(DocIdSetIterator.NO_MORE_DOCS, array);
    }

    /// <summary>
    /// Copy some matching doc IDs under <c>upTo</c> (exclusive) into the provided array and return
    /// the number of copied elements. A return value of <c>0</c> indicates that there are no matching
    /// doc IDs under <c>upTo</c> anymore. The given array must not be empty.
    /// </summary>
    public abstract int IntoArray(int upTo, int[] array);
    /// <summary>
    /// Load doc IDs below <c>upTo</c> into the provided bit set.
    /// </summary>
    /// <param name="upTo">exclusive upper bound of doc IDs to load</param>
    /// <param name="bitSet">the bit set to fill</param>
    /// <param name="offset">subtracted from doc id before setting bits</param>
    public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        ForEach(upTo, doc => bitSet.Set(doc - offset));
    }

    /// <summary>
    /// Return <c>true</c> if this stream may have remaining doc IDs. This must eventually return
    /// <c>false</c> when the stream is exhausted.
    /// </summary>
    public abstract bool MayHaveRemaining();

    /// <summary>
    /// <para>
    /// Return a new stream that is positioned at the same point as this stream and returns the same
    /// remaining doc IDs, or <c>null</c> if this stream doesn't support forking. The returned stream
    /// and this stream can then be consumed independently: consuming one doesn't advance the other.
    /// </para>
    /// <para>
    /// A forked stream is only valid as long as this stream is valid, typically until the enclosing
    /// call to <c>LeafCollector.Collect(DocIdStream)</c> returns.
    /// </para>
    /// <para>
    /// This is useful for collectors that delegate to multiple collectors, such as <see cref="MultiCollector"/>, so that every delegate can consume doc IDs in bulk. Implementations should
    /// only override this method if they can fork cheaply, typically without copying doc IDs.
    /// </para>
    /// <para>
    /// The default implementation returns <c>null</c>.
    /// </para>
    /// </summary>
    public virtual DocIdStream Fork()
    {
        return null;
    }
}

using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Iterates through the postings. NOTE: you must first call <c>NextDoc</c> before using any of the
/// per-doc methods.
/// </summary>
public abstract class PostingsEnum : DocIdSetIterator
{
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> if you don't require per-document
    /// postings in the returned enum.
    /// </summary>
    public static readonly short None = 0;
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> if you require term frequencies
    /// in the returned enum.
    /// </summary>
    public static readonly short Freqs = 1 << 3;
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> if you require term positions in
    /// the returned enum.
    /// </summary>
    public static readonly short Positions = (short)(Freqs | 1 << 4);
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> if you require offsets in the
    /// returned enum.
    /// </summary>
    public static readonly short Offsets = (short)(Positions | 1 << 5);
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> if you require payloads in the
    /// returned enum.
    /// </summary>
    public static readonly short Payloads = (short)(Positions | 1 << 6);
    /// <summary>
    /// Flag to pass to <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/> to get positions, payloads and
    /// offsets in the returned enum
    /// </summary>
    public static new readonly short All = (short)(Offsets | Payloads);
    /// <summary>
    /// Returns true if the given feature is requested in the flags, false otherwise.
    /// </summary>
    public static bool FeatureRequested(int flags, short feature)
    {
        return (flags & feature) == feature;
    }

    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsEnum()
    {
    }

    /// <summary>
    /// <para>
    /// Returns term frequency in the current document, or 1 if the field was indexed with <see cref="IndexOptions.Docs"/>. Do not call this before <c>NextDoc</c> is first called, nor after <c>NextDoc</c> returns <c>DocIdSetIterator.NoMoreDocs</c>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> if the <see cref="PostingsEnum"/> was obtain with <see cref="None"/>, the result of this
    /// method is undefined.
    /// </para>
    /// </summary>
    public abstract int Freq { get; }
    /// <summary>
    /// Returns the next position, or -1 if positions were not indexed. Calling this more than <see cref="Freq"/> times is undefined.
    /// </summary>
    public abstract int NextPosition();
    /// <summary>
    /// Returns start offset for the current position, or -1 if offsets were not indexed.
    /// </summary>
    public abstract int StartOffset { get; }
    /// <summary>
    /// Returns end offset for the current position, or -1 if offsets were not indexed.
    /// </summary>
    public abstract int EndOffset { get; }
    /// <summary>
    /// Returns the payload at this position, or null if no payload was indexed. You should not modify
    /// anything (neither members of the returned BytesRef nor bytes in the byte[]).
    /// </summary>
    public abstract BytesRef GetPayload();
    /// <summary>
    /// <para>
    /// Fill a buffer of doc IDs and frequencies with some number of doc IDs and their corresponding
    /// frequencies, starting at the current doc ID, and ending before <c>upTo</c>. Because it starts
    /// on the current doc ID, it is illegal to call this method if the current doc ID
    /// is <c>-1</c>.
    /// </para>
    /// <para>
    /// An empty buffer after this method returns indicates that there are no postings left between
    /// the current doc ID and <c>upTo</c>.
    /// </para>
    /// <para>
    /// Implementations should ideally fill the buffer with a number of entries comprised between 8
    /// and a couple hundreds, to keep heap requirements contained, while still being large enough to
    /// enable operations on the buffer to auto-vectorize efficiently.
    /// </para>
    /// <para>
    /// The default implementation is provided below:
    /// </para>
    /// <code>
    /// int batchSize = 16; // arbitrary
    /// buffer.growNoCopy(batchSize);
    /// int size = 0;
    /// for (int doc = docID(); doc &lt; upTo &amp; &amp; size &lt; batchSize; doc = nextDoc()) {
    ///   buffer.docs[size] = doc;
    ///   buffer.freqs[size] = Freq;
    ///   ++size;
    /// }
    /// buffer.size = size;
    /// </code>
    /// <para>
    /// <b>NOTE</b>: The provided <see cref="DocAndFloatFeatureBuffer"/> should not hold references to
    /// internal data structures.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void NextPostings(int upTo, DocAndFloatFeatureBuffer buffer)
    {
        // arbitrary
        int batchSize = 16;
        buffer.GrowNoCopy(batchSize);
        int size = 0;
        for (int doc = DocID; doc < upTo && size < batchSize; doc = NextDoc())
        {
            buffer.Docs[size] = doc;
            buffer.Features[size] = Freq;
            ++size;
        }

        buffer.Size = size;
    }
}

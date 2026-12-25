using Lucene.Index;
using Lucene.Store;

namespace Lucene.Codecs;

/// <summary>
/// The core terms dictionaries (BlockTermsReader, BlockTreeTermsReader) interact with a single
/// instance of this class to manage creation of <c>Lucene.Index.PostingsEnum</c> and
/// <c>Lucene.Index.ImpactsEnum</c> instances. It provides an IndexInput (termsIn) where
/// this class may read any previously stored data that it had written in its corresponding <see cref="PostingsWriterBase"/> at indexing time.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class PostingsReaderBase : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsReaderBase()
    {
    }

    /// <summary>
    /// Performs any initialization, such as reading and verifying the header from the provided terms
    /// dictionary <see cref="IndexInput"/>.
    /// </summary>
    public abstract void Init(IndexInput termsIn, SegmentReadState state);
    /// <summary>
    /// Return a newly created empty TermState
    /// </summary>
    public abstract BlockTermState NewTermState();
    /// <summary>
    /// Actually decode metadata for next term
    /// </summary>
    /// <seealso cref="PostingsWriterBase.EncodeTerm"/>
    public abstract void DecodeTerm(DataInput @in, FieldInfo fieldInfo, BlockTermState state, bool absolute);
    /// <summary>
    /// Must fully consume state, since after this call that TermState may be reused.
    /// </summary>
    public abstract PostingsEnum GetPostings(FieldInfo fieldInfo, BlockTermState state, PostingsEnum reuse, int flags);
    /// <summary>
    /// Return a <see cref="ImpactsEnum"/> that computes impacts with <c>scorer</c>.
    /// </summary>
    /// <seealso cref="GetPostings(FieldInfo, BlockTermState, PostingsEnum, int)"/>
    public abstract ImpactsEnum GetImpacts(FieldInfo fieldInfo, BlockTermState state, int flags);
    /// <summary>
    /// <para>
    /// Checks consistency of this reader.
    /// </para>
    /// <para>
    /// Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A <c>OneMerge</c> can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </para>
    /// </summary>
    /// <param name="merge">the merge to check for abort, or <c>null</c> for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    public abstract void Dispose();
}

using Lucene.Store;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Class that plugs into term dictionaries, such as <see cref="Lucene.Codecs.Lucene103.BlockTree.Lucene103BlockTreeTermsWriter"/>, and
/// handles writing postings.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="PostingsReaderBase"/>
public abstract class PostingsWriterBase : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsWriterBase()
    {
    }

    /// <summary>
    /// Called once after startup, before any terms have been added. Implementations typically write a
    /// header to the provided <c>termsOut</c>.
    /// </summary>
    public abstract void Init(IndexOutput termsOut, SegmentWriteState state);
    /// <summary>
    /// Write all postings for one term; use the provided <see cref="TermsEnum"/> to pull a <c>lucene.index.PostingsEnum</c>. This method should not re-position the <c>TermsEnum</c>! It is already positioned on the term that should be written. This method must set
    /// the bit in the provided <see cref="FixedBitSet"/> for every docID written. If no docs were written,
    /// this method should return null, and the terms dict will skip the term.
    /// </summary>
    public abstract BlockTermState WriteTerm(BytesRef term, TermsEnum termsEnum, FixedBitSet docsSeen, NormsProducer norms);
    /// <summary>
    /// Encode metadata as long[] and byte[]. <c>absolute</c> controls whether current term is delta
    /// encoded according to latest term. Usually elements in <c>longs</c> are file pointers, so each
    /// one always increases when a new term is consumed. <c>out</c> is used to write generic bytes,
    /// which are not monotonic.
    /// </summary>
    public abstract void EncodeTerm(DataOutput @out, FieldInfo fieldInfo, BlockTermState state, bool absolute);
    /// <summary>
    /// Sets the current field for writing.
    /// </summary>
    public abstract void SetField(FieldInfo fieldInfo);
    public abstract void Dispose();
}

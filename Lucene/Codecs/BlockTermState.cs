using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Holds all state required for <see cref="PostingsReaderBase"/> to produce a <c>Lucene.Index.PostingsEnum</c> without re-seeking the terms dict.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BlockTermState : OrdTermState
{
    /// <summary>
    /// how many docs have this term
    /// </summary>
    public int docFreq;
    /// <summary>
    /// total number of occurrences of this term
    /// </summary>
    public long totalTermFreq;
    /// <summary>
    /// the term's ord in the current block
    /// </summary>
    public int termBlockOrd;
    // TODO: update BTR to nuke this
    /// <summary>
    /// fp into the terms dict primary file (_X.tim) that holds this term
    /// </summary>
    public long blockFilePointer;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BlockTermState()
    {
    }

    public override void CopyFrom(TermState _other)
    {
        if (Asserts.Enabled && !(_other is BlockTermState))
            throw new InvalidOperationException("can not copy from " + _other.GetType().GetName());
        BlockTermState other = (BlockTermState)_other;
        base.CopyFrom(_other);
        docFreq = other.docFreq;
        totalTermFreq = other.totalTermFreq;
        termBlockOrd = other.termBlockOrd;
        blockFilePointer = other.blockFilePointer;
    }

    public override string ToString()
    {
        return "docFreq=" + docFreq + " totalTermFreq=" + totalTermFreq + " termBlockOrd=" + termBlockOrd + " blockFP=" + blockFilePointer;
    }
}

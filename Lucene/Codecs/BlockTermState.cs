using J2N;
using Lucene.Index;

namespace Lucene.Codecs;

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
    /// <summary>
    /// fp into the terms dict primary file (_X.tim) that holds this term
    /// </summary>
     // TODO: update BTR to nuke this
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
        BlockTermState other = (BlockTermState)(_other);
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

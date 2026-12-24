using J2N;

namespace Lucene.Index;

public class OrdTermState : TermState
{
    /// <summary>
    /// Term ordinal, i.e. its position in the full list of sorted terms.
    /// </summary>
    public long ord;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public OrdTermState()
    {
    }

    public override void CopyFrom(TermState other)
    {
        if (Asserts.Enabled && !(other is OrdTermState))
            throw new InvalidOperationException("can not copy from " + other.GetType().GetName());
        this.ord = ((OrdTermState)(other)).ord;
    }

    public override string ToString()
    {
        return "OrdTermState ord=" + ord;
    }
}

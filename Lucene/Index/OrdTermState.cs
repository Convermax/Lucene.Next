namespace Lucene.Index;

/// <summary>
/// An ordinal based <see cref="TermState"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class OrdTermState : TermState
{
    /// <summary>
    /// Term ordinal, i.e. its position in the full list of sorted terms.
    /// </summary>
    public long Ord;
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
        this.Ord = ((OrdTermState)other).Ord;
    }

    public override string ToString()
    {
        return "OrdTermState ord=" + Ord;
    }
}

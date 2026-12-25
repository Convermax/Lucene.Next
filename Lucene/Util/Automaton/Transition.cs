namespace Lucene.Util.Automaton;

/// <summary>
/// Holds one transition from an <see cref="Automaton"/>. This is typically used temporarily when iterating
/// through transitions by invoking <see cref="Automaton.InitTransition"/> and <see cref="Automaton.GetNextTransition"/>.
/// </summary>
public class Transition : IAccountable
{
    /// <summary>
    /// static estimation of bytes used
    /// </summary>
    public static readonly long BytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(Transition));
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Transition()
    {
    }

    /// <summary>
    /// Source state.
    /// </summary>
    public int Source;
    /// <summary>
    /// Destination state.
    /// </summary>
    public int Dest;
    /// <summary>
    /// Minimum accepted label (inclusive).
    /// </summary>
    public int Min;
    /// <summary>
    /// Maximum accepted label (inclusive).
    /// </summary>
    public int Max;
    /// <summary>
    /// Remembers where we are in the iteration; init to -1 to provoke exception if nextTransition is
    /// called without first initTransition.
    /// </summary>
    internal int transitionUpto = -1;
    public override string ToString()
    {
        return Source + " --> " + Dest + " " + (char)Min + "-" + (char)Max;
    }

    public virtual long RamBytesUsed => BytesUsed;
}

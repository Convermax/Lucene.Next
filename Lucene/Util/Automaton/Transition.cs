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
    public static readonly long BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Transition));
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Transition()
    {
    }

    /// <summary>
    /// Source state.
    /// </summary>
    public int source;
    /// <summary>
    /// Destination state.
    /// </summary>
    public int dest;
    /// <summary>
    /// Minimum accepted label (inclusive).
    /// </summary>
    public int min;
    /// <summary>
    /// Maximum accepted label (inclusive).
    /// </summary>
    public int max;
    /// <summary>
    /// Remembers where we are in the iteration; init to -1 to provoke exception if nextTransition is
    /// called without first initTransition.
    /// </summary>
    internal int transitionUpto = -1;
    public override string ToString()
    {
        return source + " --> " + dest + " " + (char)min + "-" + (char)max;
    }

    public virtual long RamBytesUsed()
    {
        return BYTES_USED;
    }
}

namespace Lucene.Util.Automaton;

/// <summary>
/// Pair of states.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class StatePair
{
    // only mike knows what it does (do not expose)
    internal int s;
    /// <summary>
    /// first state
    /// </summary>
    public readonly int s1;
    /// <summary>
    /// second state
    /// </summary>
    public readonly int s2;
    internal StatePair(int s, int s1, int s2)
    {
        this.s = s;
        this.s1 = s1;
        this.s2 = s2;
    }

    /// <summary>
    /// Constructs a new state pair.
    /// </summary>
    /// <param name = "s1">first state</param>
    /// <param name = "s2">second state</param>
    public StatePair(int s1, int s2)
    {
        this.s1 = s1;
        this.s2 = s2;
        this.s = -1;
    }

    /// <summary>
    /// Checks for equality.
    /// </summary>
    /// <param name="obj">object to compare with</param>
    /// <returns>true if <c>obj</c> represents the same pair of states as this pair</returns>
    public override bool Equals(object obj)
    {
        if (obj is StatePair p)
        {
            return p.s1 == s1 && p.s2 == s2;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Returns hash code.
    /// </summary>
    /// <returns>hash code</returns>
    public override int GetHashCode()
    {
        // Don't use s1 ^ s2 since it's vulnerable to the case where s1 == s2 always --> hashCode = 0,
        // e.g. if you call AutomatonTestUtil.sameLanguage,
        // passing the same automaton against itself:
        return s1 * 31 + s2;
    }

    public override string ToString()
    {
        return "StatePair(s1=" + s1 + " s2=" + s2 + ")";
    }
}

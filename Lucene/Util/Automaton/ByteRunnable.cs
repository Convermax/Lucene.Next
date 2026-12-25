namespace Lucene.Util.Automaton;

/// <summary>
/// A runnable automaton accepting byte array as input
/// </summary>
public interface IByteRunnable
{
    /// <summary>
    /// Returns the state obtained by reading the given char from the given state. Returns -1 if not
    /// obtaining any such state.
    /// </summary>
    /// <param name = "state">the last state</param>
    /// <param name = "c">the input codepoint</param>
    /// <returns>the next state, -1 if no such transaction</returns>
    int Step(int state, int c);
    /// <summary>
    /// Returns acceptance status for given state.
    /// </summary>
    /// <param name = "state">the state</param>
    /// <returns>whether the state is accepted</returns>
    bool IsAccept(int state);

    /// <summary>
    /// Returns true if this state can accept all remaining suffixes from now on.
    /// </summary>
    /// <param name = "state">the state</param>
    /// <returns>whether this state can accept all remaining suffixes.</returns>
    bool IsMatchAllSuffix(int state)
    {
        return false;
    }

    /// <summary>
    /// Returns true if this automaton can report match-all-suffix states via <c>IsMatchAllSuffix(int)</c>.
    /// </summary>
    bool HasMatchAllSuffixStates()
    {
        return false;
    }

    /// <summary>
    /// Returns number of states this automaton has, note this may not be an accurate number in case of
    /// NFA
    /// </summary>
    /// <returns>number of states</returns>
    int GetSize();
    /// <summary>
    /// Returns true if the given byte array is accepted by this automaton
    /// </summary>
    bool Run(byte[] s, int offset, int length)
    {
        int p = 0;
        int l = offset + length;
        for (int i = offset; i < l; i++)
        {
            p = Step(p, s[i] & 0xFF);
            if (p == -1)
                return false;
        }

        return IsAccept(p);
    }
}

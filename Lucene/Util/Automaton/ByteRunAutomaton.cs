namespace Lucene.Util.Automaton;

public class ByteRunAutomaton : RunAutomaton, ByteRunnable
{
    /// <summary>
    /// Converts incoming automaton to byte-based (UTF32ToUTF8) first
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    public ByteRunAutomaton(Lucene.Util.Automaton.Automaton a) : this(a, false)
    {
    }

    /// <summary>
    /// expert: if isBinary is true, the input is already byte-based
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    public ByteRunAutomaton(Lucene.Util.Automaton.Automaton a, bool isBinary) : this(a, isBinary, false)
    {
    }

    /// <summary>
    /// expert: if isBinary is true, the input is already byte-based
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    internal ByteRunAutomaton(Lucene.Util.Automaton.Automaton a, bool isBinary, bool computeMatchAllSuffix) : base(isBinary ? a : Convert(a), 256, computeMatchAllSuffix)
    {
    }

    internal static Lucene.Util.Automaton.Automaton Convert(Lucene.Util.Automaton.Automaton a)
    {
        if (!a.IsDeterministic())
        {
            throw new ArgumentException("Automaton must be deterministic");
        }

        // we checked the input is a DFA, according to mike this determinization is contained :)
        return Operations.Determinize(new UTF32ToUTF8().Convert(a), int.MaxValue);
    }
}

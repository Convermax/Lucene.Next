using System.Text;

namespace Lucene.Util.Automaton;

/// <summary>
/// Finite-state automaton with fast run operation. The initial state is always 0.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class RunAutomaton : IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(RunAutomaton));
    internal readonly Automaton automaton;
    internal readonly int alphabetSize;
    internal readonly int size;
    internal readonly FixedBitSet accept;
    // Ahead of Java: #16564, the states that accept every suffix
    internal readonly FixedBitSet matchAllSuffix;
    // delta(state,c) = transitions[state*points.length +
    internal readonly int[] transitions;
    // getCharClass(c)]
    // char interval start points
    internal readonly int[] points;
    // map from char number to class
    internal readonly int[] classmap;
    /// <summary>
    /// Constructs a new <c>RunAutomaton</c> from a deterministic <c>Automaton</c>.
    /// </summary>
    /// <param name="a">an automaton</param>
    /// <exception cref="ArgumentException">if the automaton is not deterministic</exception>
    protected RunAutomaton(Automaton a, int alphabetSize) : this(a, alphabetSize, false)
    {
    }

    /// <summary>
    /// Constructs a new <c>RunAutomaton</c> from a deterministic <c>Automaton</c>.
    /// </summary>
    /// <param name="a">an automaton</param>
    /// <param name="computeMatchAllSuffix">whether to compute states that can accept all remaining suffixes</param>
    /// <exception cref="ArgumentException">if the automaton is not deterministic</exception>
    protected RunAutomaton(Automaton a, int alphabetSize, bool computeMatchAllSuffix)
    {
        this.alphabetSize = alphabetSize;
        if (!a.IsDeterministic)
        {
            throw new ArgumentException("Automaton must be deterministic");
        }

        this.automaton = a;
        points = a.GetStartPoints();
        size = Math.Max(1, a.NumStates);
        accept = new FixedBitSet(size);
        matchAllSuffix = computeMatchAllSuffix ? new FixedBitSet(size) : null;
        transitions = new int[size * points.Length];
        Arrays.Fill(transitions, -1);
        Transition transition = new Transition();
        for (int n = 0, states = a.NumStates; n < states; n++)
        {
            if (a.IsAccept(n))
            {
                accept.Set(n);
                if (matchAllSuffix != null && ComputeMatchAllSuffix(n))
                {
                    matchAllSuffix.Set(n);
                }
            }

            // Java looks up each point. But the transitions are in order, and each begins at a point
            Span<int> row = transitions.AsSpan(n * points.Length, points.Length);
            int count = a.InitTransition(n, transition), c = 0;
            for (int t = 0; t < count; t++)
            {
                a.GetNextTransition(transition);
                if (Asserts.Enabled && !(transition.Dest < size))
                    throw new InvalidOperationException("transition.Dest<size");
                while (points[c] < transition.Min)
                    c++;
                for (; c < points.Length && points[c] <= transition.Max; c++)
                    row[c] = transition.Dest;
            }
        }

        /*
         * Set alphabet table for optimal run performance.
         */
        classmap = new int[Math.Min(256, alphabetSize)];
        int i = 0;
        for (int j = 0; j < classmap.Length; j++)
        {
            if (i + 1 < points.Length && j == points[i + 1])
            {
                i++;
            }

            classmap[j] = i;
        }
    }

    /// <summary>
    /// Returns true if this state can accept all remaining byte suffixes.
    /// </summary>
    private bool ComputeMatchAllSuffix(int state)
    {
        if (Asserts.Enabled && !automaton.IsAccept(state))
            throw new InvalidOperationException("automaton.IsAccept(state)");
        Transition transition = new Transition();
        int numTransitions = automaton.GetNumTransitions(state);
        // Apply to PrefixQuery, TermRangeQuery, custom binary Automata.
        if (numTransitions == 1)
        {
            automaton.GetTransition(state, 0, transition);
            if (transition.Dest == state && transition.Min == 0 && transition.Max == alphabetSize - 1)
            {
                return true;
            }
        }

        // TODO: Also recognize equivalent match-all-suffix states after UTF32ToUTF8 splits a
        // match-any-codepoint transition into multiple UTF-8 byte transitions. e.g. those used by
        // RegexpQuery and WildcardQuery.
        return false;
    }

    /// <summary>
    /// Returns a string representation of this automaton.
    /// </summary>
    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("initial state: 0\n");
        for (int i = 0; i < size; i++)
        {
            b.Append("state ").Append(i);
            if (accept[i])
                b.Append(" [accept]:\n");
            else
                b.Append(" [reject]:\n");
            if (matchAllSuffix != null && matchAllSuffix.Get(i))
                b.Append(" [matchAllSuffix]:\n");
            for (int j = 0; j < points.Length; j++)
            {
                int k = transitions[i * points.Length + j];
                if (k != -1)
                {
                    int min = points[j];
                    int max;
                    if (j + 1 < points.Length)
                        max = points[j + 1] - 1;
                    else
                        max = alphabetSize;
                    b.Append(" ");
                    Automaton.AppendCharString(min, b);
                    if (min != max)
                    {
                        b.Append("-");
                        Automaton.AppendCharString(max, b);
                    }

                    b.Append(" -> ").Append(k).Append("\n");
                }
            }
        }

        return b.ToString();
    }

    /// <summary>
    /// Returns number of states in automaton.
    /// </summary>
    public int Size => size;

    /// <summary>
    /// Returns acceptance status for given state.
    /// </summary>
    /// <param name="state">the state</param>
    /// <returns>whether the state is accepted</returns>
    public bool IsAccept(int state)
    {
        return accept[state];
    }

    /// <summary>
    /// <para>
    /// Returns true if this state can accept all remaining suffixes from now on.
    /// </para>
    /// <para>
    /// NOTE: This method must only be called when <see cref="HasMatchAllSuffixStates"/> returns <c>true</c>.
    /// </para>
    /// </summary>
    /// <param name="state">the state</param>
    /// <returns>whether this state can accept all remaining suffixes.</returns>
    public bool IsMatchAllSuffix(int state)
    {
        if (Asserts.Enabled && !(matchAllSuffix != null))
            throw new InvalidOperationException("matchAllSuffix!=null");
        return matchAllSuffix.Get(state);
    }

    /// <summary>
    /// Returns true if match-all-suffix state information was computed for this automaton.
    /// </summary>
    public bool HasMatchAllSuffixStates => matchAllSuffix != null;

    /// <summary>
    /// Returns array of codepoint class interval start points. The array should not be modified by the
    /// caller.
    /// </summary>
    public int[] CharIntervals => (int[])points.Clone();

    /// <summary>
    /// Gets character class of given codepoint
    /// </summary>
    internal int GetCharClass(int c)
    {
        // binary search
        int a = 0;
        int b = points.Length;
        while (b - a > 1)
        {
            int d = (a + b) >>> 1;
            if (points[d] > c)
                b = d;
            else if (points[d] < c)
                a = d;
            else
                return d;
        }

        return a;
    }

    /// <summary>
    /// Returns the state obtained by reading the given char from the given state. Returns -1 if not
    /// obtaining any such state. (If the original <c>Automaton</c> had no dead states, -1 is
    /// returned here if and only if a dead state is entered in an equivalent automaton with a total
    /// transition function.)
    /// </summary>
    public int Step(int state, int c)
    {
        if (Asserts.Enabled && !(c < alphabetSize))
            throw new InvalidOperationException("c<alphabetSize");
        if (c >= classmap.Length)
        {
            return transitions[state * points.Length + GetCharClass(c)];
        }
        else
        {
            return transitions[state * points.Length + classmap[c]];
        }
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + alphabetSize;
        result = prime * result + points.Length;
        result = prime * result + size;
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        RunAutomaton other = (RunAutomaton)obj;
        if (alphabetSize != other.alphabetSize)
            return false;
        if (size != other.size)
            return false;
        if (!Arrays.Equals(points, other.points))
            return false;
        if (!accept.Equals(other.accept))
            return false;
        if (!Objects.Equals(matchAllSuffix, other.matchAllSuffix))
            return false;
        if (!Arrays.Equals(transitions, other.transitions))
            return false;
        return true;
    }

    public virtual long RamBytesUsed => BaseRamBytes + accept.RamBytesUsed + (matchAllSuffix == null ? 0 : matchAllSuffix.RamBytesUsed) + RamUsageEstimator.SizeOfObject(automaton) + RamUsageEstimator.SizeOfObject(classmap) + RamUsageEstimator.SizeOfObject(points) + RamUsageEstimator.SizeOfObject(transitions);
}

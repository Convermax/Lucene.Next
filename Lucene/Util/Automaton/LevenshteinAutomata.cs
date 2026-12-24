using Lucene.Internal.Hppc;

namespace Lucene.Util.Automaton;

/// <summary>
/// <para>
/// Class to construct DFAs that match a word within some edit distance.
/// </para>
/// <para>
/// Implements the algorithm described in: Schulz and Mihov: Fast String Correction with
/// Levenshtein Automata
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LevenshteinAutomata
{
    /// <summary>
    /// Maximum edit distance this class can generate an automaton for.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static readonly int MAXIMUM_SUPPORTED_DISTANCE = 2;
    /* input word */
    internal readonly int[] word;
    /* the automata alphabet. */
    internal readonly int[] alphabet;
    /* the maximum symbol in the alphabet (e.g. 255 for UTF-8 or 10FFFF for UTF-32) */
    internal readonly int alphaMax;
    /* the ranges outside of alphabet */
    internal readonly int[] rangeLower;
    internal readonly int[] rangeUpper;
    internal int numRanges = 0;
    internal LevenshteinAutomata.ParametricDescription[] descriptions;
    /// <summary>
    /// Create a new LevenshteinAutomata for some input String. Optionally count transpositions as a
    /// primitive edit.
    /// </summary>
    public LevenshteinAutomata(string input, bool withTranspositions) : this(CodePoints(input), Character.MaxCodePoint, withTranspositions)
    {
    }

    /// <summary>
    /// Expert: specify a custom maximum possible symbol (alphaMax); default is
    /// Character.MaxCodePoint.
    /// </summary>
    public LevenshteinAutomata(int[] word, int alphaMax, bool withTranspositions)
    {
        this.word = word;
        this.alphaMax = alphaMax;
        // calculate the alphabet
        IntHashSet set = new IntHashSet();
        for (int i = 0; i < word.Length; i++)
        {
            int v = word[i];
            if (v > alphaMax)
            {
                throw new ArgumentException("alphaMax exceeded by symbol " + v + " in word");
            }

            set.Add(v);
        }

        alphabet = set.ToArray();
        Arrays.Sort(alphabet);
        rangeLower = new int[alphabet.Length + 2];
        rangeUpper = new int[alphabet.Length + 2];
        // calculate the unicode range intervals that exclude the alphabet
        // these are the ranges for all unicode characters not in the alphabet
        int lower = 0;
        for (int i = 0; i < alphabet.Length; i++)
        {
            int higher = alphabet[i];
            if (higher > lower)
            {
                rangeLower[numRanges] = lower;
                rangeUpper[numRanges] = higher - 1;
                numRanges++;
            }

            lower = higher + 1;
        }

        /* add the final endpoint */
        if (lower <= alphaMax)
        {
            rangeLower[numRanges] = lower;
            rangeUpper[numRanges] = alphaMax;
            numRanges++;
        }

        descriptions = new LevenshteinAutomata.ParametricDescription[]
        {
            null,
            withTranspositions ? new Lev1TParametricDescription(word.Length) : new Lev1ParametricDescription(word.Length),
            withTranspositions ? new Lev2TParametricDescription(word.Length) : new Lev2ParametricDescription(word.Length)
        };
    }

    private static int[] CodePoints(string input)
    {
        int length = Character.CodePointCount(input, 0, input.Length);
        int[] word = new int[length];
        for (int i = 0, j = 0, cp = 0; i < input.Length; i += Character.CharCount(cp))
        {
            word[j++] = cp = input.CodePointAt(i);
        }

        return word;
    }

    /// <summary>
    /// <para>
    /// Compute a DFA that accepts all strings within an edit distance of <c>n</c>.
    /// </para>
    /// <para>
    /// All automata have the following properties:
    /// </para>
    /// <list type="bullet">
    /// <item><description>They are deterministic (DFA).</description></item>
    /// <item><description>There are no transitions to dead states.</description></item>
    /// <item><description>They are not minimal (some transitions could be combined).</description></item>
    /// </list>
    /// </summary>
    public virtual Automaton ToAutomaton(int n)
    {
        return ToAutomaton(n, "");
    }

    /// <summary>
    /// <para>
    /// Compute a DFA that accepts all strings within an edit distance of <c>n</c>, matching the
    /// specified exact prefix.
    /// </para>
    /// <para>
    /// All automata have the following properties:
    /// </para>
    /// <list type="bullet">
    /// <item><description>They are deterministic (DFA).</description></item>
    /// <item><description>There are no transitions to dead states.</description></item>
    /// <item><description>They are not minimal (some transitions could be combined).</description></item>
    /// </list>
    /// </summary>
    public virtual Automaton ToAutomaton(int n, string prefix)
    {
        if (Asserts.Enabled && !(prefix != null))
            throw new InvalidOperationException("prefix!=null");
        if (n == 0)
        {
            return Automata.MakeString(prefix + UnicodeUtil.NewString(word, 0, word.Length));
        }

        if (n >= descriptions.Length)
            return null;
        int range = 2 * n + 1;
        LevenshteinAutomata.ParametricDescription description = descriptions[n];
        // the number of states is based on the length of the word and n
        int numStates = description.Size();
        int numTransitions = numStates * Math.Min(1 + 2 * n, alphabet.Length);
        int prefixStates = prefix != null ? prefix.CodePointCount(0, prefix.Length) : 0;
        Automaton a = new Automaton(numStates + prefixStates, numTransitions);
        int lastState;
        if (prefix != null)
        {
            // Insert prefix
            lastState = a.CreateState();
            for (int i = 0, cp = 0; i < prefix.Length; i += Character.CharCount(cp))
            {
                int state = a.CreateState();
                cp = prefix.CodePointAt(i);
                a.AddTransition(lastState, state, cp, cp);
                lastState = state;
            }
        }
        else
        {
            lastState = a.CreateState();
        }

        int stateOffset = lastState;
        a.SetAccept(lastState, description.IsAccept(0));
        // create all states, and mark as accept states if appropriate
        for (int i = 1; i < numStates; i++)
        {
            int state = a.CreateState();
            a.SetAccept(state, description.IsAccept(i));
        }

        // TODO: this creates bogus states/transitions (states are final, have self loops, and can't be
        // reached from an init state)
        // create transitions from state to state
        for (int k = 0; k < numStates; k++)
        {
            int xpos = description.GetPosition(k);
            if (xpos < 0)
                continue;
            int end = xpos + Math.Min(word.Length - xpos, range);
            for (int x = 0; x < alphabet.Length; x++)
            {
                int ch = alphabet[x];
                // get the characteristic vector at this position wrt ch
                int cvec = GetVector(ch, xpos, end);
                int trdest = description.Transition(k, xpos, cvec);
                if (trdest >= 0)
                {
                    a.AddTransition(stateOffset + k, stateOffset + trdest, ch);
                }
            }

            // add transitions for all other chars in unicode
            // by definition, their characteristic vectors are always 0,
            // because they do not exist in the input string.
            // by definition
            int dest = description.Transition(k, xpos, 0);
            if (dest >= 0)
            {
                for (int r = 0; r < numRanges; r++)
                {
                    a.AddTransition(stateOffset + k, stateOffset + dest, rangeLower[r], rangeUpper[r]);
                }
            }
        }

        a.FinishState();
        Automaton automaton = Operations.RemoveDeadStates(a);
        if (Asserts.Enabled && !automaton.IsDeterministic())
            throw new InvalidOperationException("automaton.IsDeterministic()");
        return automaton;
    }

    /// <summary>
    /// Get the characteristic vector <c>X(x, V)</c> where V is <c>substring(pos, end)</c>
    /// </summary>
    internal virtual int GetVector(int x, int pos, int end)
    {
        int vector = 0;
        for (int i = pos; i < end; i++)
        {
            vector <<= 1;
            if (word[i] == x)
                vector |= 1;
        }

        return vector;
    }

    /// <summary>
    /// <para>
    /// A ParametricDescription describes the structure of a Levenshtein DFA for some degree n.
    /// </para>
    /// <para>
    /// There are four components of a parametric description, all parameterized on the length of
    /// the word <c>w</c>:
    /// </para>
    /// <list type="number">
    /// <item><description>The number of states: <c>Size()</c></description></item>
    /// <item><description>The set of final states: <c>IsAccept(int)</c></description></item>
    /// <item><description>The transition function: <c>Transition(int, int, int)</c></description></item>
    /// <item><description>Minimal boundary function: <c>GetPosition(int)</c></description></item>
    /// </list>
    /// </summary>
    internal abstract class ParametricDescription
    {
        protected readonly int w;
        protected readonly int n;
        private readonly int[] minErrors;
        internal ParametricDescription(int w, int n, int[] minErrors)
        {
            this.w = w;
            this.n = n;
            this.minErrors = minErrors;
        }

        /// <summary>
        /// Return the number of states needed to compute a Levenshtein DFA
        /// </summary>
        internal virtual int Size()
        {
            return minErrors.Length * (w + 1);
        }

        /// <summary>
        /// Returns true if the <c>state</c> in any Levenshtein DFA is an accept state (final
        /// state).
        /// </summary>
        internal virtual bool IsAccept(int absState)
        {
            // decode absState -> state, offset
            int state = absState / (w + 1);
            int offset = absState % (w + 1);
            if (Asserts.Enabled && !(offset >= 0))
                throw new InvalidOperationException("offset>=0");
            return w - offset + minErrors[state] <= n;
        }

        /// <summary>
        /// Returns the position in the input word for a given <c>state</c>. This is the minimal
        /// boundary for the state.
        /// </summary>
        internal virtual int GetPosition(int absState)
        {
            return absState % (w + 1);
        }

        /// <summary>
        /// Returns the state number for a transition from the given <c>state</c>, assuming <c>position</c> and characteristic vector <c>vector</c>
        /// </summary>
        internal abstract int Transition(int state, int position, int vector);
        private static readonly long[] MASKS = new long[]
        {
            0x1,
            0x3,
            0x7,
            0xf,
            0x1f,
            0x3f,
            0x7f,
            0xff,
            0x1ff,
            0x3ff,
            0x7ff,
            0xfff,
            0x1fff,
            0x3fff,
            0x7fff,
            0xffff,
            0x1ffff,
            0x3ffff,
            0x7ffff,
            0xfffff,
            0x1fffff,
            0x3fffff,
            0x7fffff,
            0xffffff,
            0x1ffffff,
            0x3ffffff,
            0x7ffffff,
            0xfffffff,
            0x1fffffff,
            0x3fffffff,
            0x7fffffffL,
            0xffffffffL,
            0x1ffffffffL,
            0x3ffffffffL,
            0x7ffffffffL,
            0xfffffffffL,
            0x1fffffffffL,
            0x3fffffffffL,
            0x7fffffffffL,
            0xffffffffffL,
            0x1ffffffffffL,
            0x3ffffffffffL,
            0x7ffffffffffL,
            0xfffffffffffL,
            0x1fffffffffffL,
            0x3fffffffffffL,
            0x7fffffffffffL,
            0xffffffffffffL,
            0x1ffffffffffffL,
            0x3ffffffffffffL,
            0x7ffffffffffffL,
            0xfffffffffffffL,
            0x1fffffffffffffL,
            0x3fffffffffffffL,
            0x7fffffffffffffL,
            0xffffffffffffffL,
            0x1ffffffffffffffL,
            0x3ffffffffffffffL,
            0x7ffffffffffffffL,
            0xfffffffffffffffL,
            0x1fffffffffffffffL,
            0x3fffffffffffffffL,
            0x7fffffffffffffffL
        };
        protected virtual int Unpack(long[] data, int index, int bitsPerValue)
        {
            long bitLoc = bitsPerValue * (long)index;
            int dataLoc = (int)(bitLoc >> 6);
            int bitStart = (int)(bitLoc & 63);
            // System.out.println("index=" + index + " dataLoc=" + dataLoc + " bitStart=" + bitStart + "
            // bitsPerV=" + bitsPerValue);
            if (bitStart + bitsPerValue <= 64)
            {
                // not split
                return (int)((data[dataLoc] >> bitStart) & MASKS[bitsPerValue - 1]);
            }
            else
            {
                // split
                int part = 64 - bitStart;
                return (int)(((data[dataLoc] >> bitStart) & MASKS[part - 1]) + ((data[1 + dataLoc] & MASKS[bitsPerValue - part - 1]) << part));
            }
        }
    }
}

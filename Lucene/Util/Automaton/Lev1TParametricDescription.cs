namespace Lucene.Util.Automaton;

/// <summary>
/// Parametric description for generating a Levenshtein automaton of degree 1, with transpositions as
/// primitive edits. The comment in Lev1ParametricDescription may be helpful for you to understand
/// this class.
/// </summary>
/// <seealso cref="Lev1ParametricDescription"/>
internal class Lev1TParametricDescription : LevenshteinAutomata.ParametricDescription
{
    internal override int Transition(int absState, int position, int vector)
    {
        // null absState should never be passed in
        if (Asserts.Enabled && !(absState != -1))
            throw new InvalidOperationException("absState!=-1");
        // decode absState -> state, offset
        int state = absState / (w + 1);
        int offset = absState % (w + 1);
        if (Asserts.Enabled && !(offset >= 0))
            throw new InvalidOperationException("offset>=0");
        if (position == w)
        {
            if (state < 2)
            {
                int loc = vector * 2 + state;
                offset += Unpack(offsetIncrs0, loc, 1);
                state = Unpack(toStates0, loc, 2) - 1;
            }
        }
        else if (position == w - 1)
        {
            if (state < 3)
            {
                int loc = vector * 3 + state;
                offset += Unpack(offsetIncrs1, loc, 1);
                state = Unpack(toStates1, loc, 2) - 1;
            }
        }
        else if (position == w - 2)
        {
            if (state < 6)
            {
                int loc = vector * 6 + state;
                offset += Unpack(offsetIncrs2, loc, 2);
                state = Unpack(toStates2, loc, 3) - 1;
            }
        }
        else
        {
            if (state < 6)
            {
                int loc = vector * 6 + state;
                offset += Unpack(offsetIncrs3, loc, 2);
                state = Unpack(toStates3, loc, 3) - 1;
            }
        }

        if (state == -1)
        {
            // null state
            return -1;
        }
        else
        {
            // translate back to abs
            return state * (w + 1) + offset;
        }
    }

    // 1 vectors; 2 states per vector; array length = 2
    private static readonly long[] toStates0 = new long[]
    {
        0x2L
    };
    private static readonly long[] offsetIncrs0 = new long[]
    {
        0x0L
    };
    // 2 vectors; 3 states per vector; array length = 6
    private static readonly long[] toStates1 = new long[]
    {
        0xa43L
    };
    private static readonly long[] offsetIncrs1 = new long[]
    {
        0x38L
    };
    // 4 vectors; 6 states per vector; array length = 24
    private static readonly long[] toStates2 = new long[]
    {
        unchecked((long)0xb45a491412180003L),
        0x69L
    };
    private static readonly long[] offsetIncrs2 = new long[]
    {
        0x5555558a0000L
    };
    // 8 vectors; 6 states per vector; array length = 48
    private static readonly long[] toStates3 = new long[]
    {
        unchecked((long)0xa1904864900c0003L),
        0x5a6d196a45a49169L,
        0x9634L
    };
    private static readonly long[] offsetIncrs3 = new long[]
    {
        0x5555ba08a0fc0000L,
        0x55555555L
    };
    public Lev1TParametricDescription(int w) : base(w, 1, new int[] { 0, 1, 0, -1, -1, -1 })
    {
    }
}

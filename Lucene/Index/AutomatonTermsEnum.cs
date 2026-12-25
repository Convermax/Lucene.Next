using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A FilteredTermsEnum that enumerates terms based upon what is accepted by a DFA.
/// </para>
/// <para>
/// The algorithm is such:
/// </para>
/// <list type="number">
/// <item><description>As long as matches are successful, keep reading sequentially.</description></item>
/// <item><description>When a match fails, skip to the next string in lexicographic order that does not enter a
///       reject state.</description></item>
/// </list>
/// <para>
/// The algorithm does not attempt to actually skip to the next string that is completely
/// accepted. This is not possible when the language accepted by the FSM is not finite (i.e. *
/// operator).
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class AutomatonTermsEnum : FilteredTermsEnum
{
    // a tableized array-based form of the DFA
    private readonly IByteRunnable byteRunnable;
    // common suffix of the automaton
    private readonly BytesRef commonSuffixRef;
    // true if the automaton accepts a finite language
    private readonly bool finite;
    // array of sorted transitions for each state, indexed by state number
    private readonly ITransitionAccessor transitionAccessor;
    // Used for visited state tracking: each short records gen when we last
    // visited the state; we use gens to avoid having to clear
    private short[] visited;
    private short curGen;
    // the reference used for seeking forwards through the term dictionary
    private readonly BytesRefBuilder seekBytesRef = new BytesRefBuilder();
    // true if we are enumerating an infinite portion of the DFA.
    // in this case it is faster to drive the query based on the terms dictionary.
    // when this is true, linearUpperBound indicate the end of range
    // of terms where we should simply do sequential reads instead.
    private bool linear;
    private readonly BytesRef linearUpperBound = new BytesRef();
    private readonly Transition transition = new Transition();
    private readonly IntsRefBuilder savedStates = new IntsRefBuilder();
    /// <summary>
    /// Construct an enumerator based upon an automaton, enumerating the specified field, working on a
    /// supplied TermsEnum
    /// </summary>
    /// <param name = "compiled">CompiledAutomaton</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public AutomatonTermsEnum(TermsEnum tenum, CompiledAutomaton compiled) : base(tenum)
    {
        if (compiled.type != CompiledAutomaton.AutomatonType.NORMAL)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }

        this.finite = compiled.finite;
        this.byteRunnable = compiled.GetByteRunnable();
        this.transitionAccessor = compiled.GetTransitionAccessor();
        this.commonSuffixRef = compiled.commonSuffixRef;
        // No need to track visited states for a finite language without loops.
        visited = finite ? null : new short[byteRunnable.GetSize()];
    }

    /// <summary>
    /// Records the given state has been visited.
    /// </summary>
    private void SetVisited(int state)
    {
        if (!finite)
        {
            if (state >= visited.Length)
            {
                visited = ArrayUtil.Grow(visited, state + 1);
            }

            visited[state] = curGen;
        }
    }

    /// <summary>
    /// Indicates whether the given state has been visited.
    /// </summary>
    private bool IsVisited(int state)
    {
        return !finite && state < visited.Length && visited[state] == curGen;
    }

    /// <summary>
    /// Returns true if the term matches the automaton. Also stashes away the term to assist with smart
    /// enumeration.
    /// </summary>
    protected override AcceptStatus Accept(BytesRef term)
    {
        if (commonSuffixRef == null || StringHelper.EndsWith(term, commonSuffixRef))
        {
            if (byteRunnable.Run(term.bytes, term.offset, term.length))
                return linear ? AcceptStatus.YES : AcceptStatus.YES_AND_SEEK;
            else
                return (linear && term.CompareTo(linearUpperBound) < 0) ? AcceptStatus.NO : AcceptStatus.NO_AND_SEEK;
        }
        else
        {
            return (linear && term.CompareTo(linearUpperBound) < 0) ? AcceptStatus.NO : AcceptStatus.NO_AND_SEEK;
        }
    }

    protected override BytesRef NextSeekTerm(BytesRef term)
    {
        // System.out.println("ATE.nextSeekTerm term=" + term);
        if (term == null)
        {
            if (Asserts.Enabled && !(seekBytesRef.Length() == 0))
                throw new InvalidOperationException("seekBytesRef.Length()==0");
            // return the empty term, as it's valid
            if (byteRunnable.IsAccept(0))
            {
                return seekBytesRef.Get();
            }
        }
        else
        {
            seekBytesRef.CopyBytes(term);
        }

        // seek to the next possible string;
        if (NextString())
        {
            // reposition
            return seekBytesRef.Get();
        }
        else
        {
            // no more possible strings can match
            return null;
        }
    }

    /// <summary>
    /// Sets the enum to operate in linear fashion, as we have found a looping transition at position:
    /// we set an upper bound and act like a TermRangeQuery for this portion of the term space.
    /// </summary>
    private void SetLinear(int position)
    {
        if (Asserts.Enabled && !(linear == false))
            throw new InvalidOperationException("linear==false");
        int state = 0;
        int maxInterval = 0xff;
        // System.out.println("setLinear pos=" + position + " seekbytesRef=" + seekBytesRef);
        for (int i = 0; i < position; i++)
        {
            state = byteRunnable.Step(state, seekBytesRef.ByteAt(i) & 0xff);
            if (Asserts.Enabled && !(state >= 0))
                throw new InvalidOperationException("state=" + state);
        }

        int numTransitions = transitionAccessor.GetNumTransitions(state);
        transitionAccessor.InitTransition(state, transition);
        for (int i = 0; i < numTransitions; i++)
        {
            transitionAccessor.GetNextTransition(transition);
            if (transition.min <= (seekBytesRef.ByteAt(position) & 0xff) && (seekBytesRef.ByteAt(position) & 0xff) <= transition.max)
            {
                maxInterval = transition.max;
                break;
            }
        }

        // 0xff terms don't get the optimization... not worth the trouble.
        if (maxInterval != 0xff)
            maxInterval++;
        int length = position + 1;
        /* position + maxTransition */
        if (linearUpperBound.bytes.Length < length)
        {
            linearUpperBound.bytes = new byte[ArrayUtil.Oversize(length, sizeof(byte))];
        }

        Array.Copy(seekBytesRef.Bytes(), 0, linearUpperBound.bytes, 0, position);
        linearUpperBound.bytes[position] = (byte)maxInterval;
        linearUpperBound.length = length;
        linear = true;
    }

    /// <summary>
    /// <para>
    /// Increments the byte buffer to the next String in binary order after s that will not put the
    /// machine into a reject state. If such a string does not exist, returns false.
    /// </para>
    /// <para>
    /// The correctness of this method depends upon the automaton being deterministic, and having no
    /// transitions to dead states.
    /// </para>
    /// </summary>
    /// <returns>true if more possible solutions exist for the DFA</returns>
    private bool NextString()
    {
        int state;
        int pos = 0;
        savedStates.Grow(seekBytesRef.Length() + 1);
        savedStates.SetIntAt(0, 0);
        while (true)
        {
            if (!finite && ++curGen == 0)
            {
                // Clear the visited states every time curGen wraps (so very infrequently to not impact
                // average perf).
                Arrays.Fill(visited, (short)-1);
            }

            linear = false;
            // walk the automaton until a character is rejected.
            for (state = savedStates.IntAt(pos); pos < seekBytesRef.Length(); pos++)
            {
                SetVisited(state);
                int nextState = byteRunnable.Step(state, seekBytesRef.ByteAt(pos) & 0xff);
                if (nextState == -1)
                    break;
                savedStates.SetIntAt(pos + 1, nextState);
                // we found a loop, record it for faster enumeration
                if (!linear && IsVisited(nextState))
                {
                    SetLinear(pos);
                }

                state = nextState;
            }

            // take the useful portion, and the last non-reject state, and attempt to
            // append characters that will match.
            if (NextString(state, pos))
            {
                return true;
            }
            else
            {
                /* no more solutions exist from this useful portion, backtrack */
                if ((pos = Backtrack(pos)) < 0)
                {
                    /* no more solutions at all */
                    return false;
                }

                int newState = byteRunnable.Step(savedStates.IntAt(pos), seekBytesRef.ByteAt(pos) & 0xff);
                if (newState >= 0 && byteRunnable.IsAccept(newState))
                {
                    /* String is good to go as-is */
                    return true;
                }

                /* else advance further */
                // TODO: paranoia? if we backtrack thru an infinite DFA, the loop detection is important!
                // for now, restart from scratch for all infinite DFAs
                if (!finite)
                    pos = 0;
            }
        }
    }

    /// <summary>
    /// <para>
    /// Returns the next String in lexicographic order that will not put the machine into a reject
    /// state.
    /// </para>
    /// <para>
    /// This method traverses the DFA from the given position in the String, starting at the given
    /// state.
    /// </para>
    /// <para>
    /// If this cannot satisfy the machine, returns false. This method will walk the minimal path,
    /// in lexicographic order, as long as possible.
    /// </para>
    /// <para>
    /// If this method returns false, then there might still be more solutions, it is necessary to
    /// backtrack to find out.
    /// </para>
    /// </summary>
    /// <param name="state">current non-reject state</param>
    /// <param name="position">useful portion of the string</param>
    /// <returns>true if more possible solutions exist for the DFA from this position</returns>
    private bool NextString(int state, int position)
    {
        /*
         * the next lexicographic character must be greater than the existing
         * character, if it exists.
         */
        int c = 0;
        if (position < seekBytesRef.Length())
        {
            c = seekBytesRef.ByteAt(position) & 0xff;
            // if the next byte is 0xff and is not part of the useful portion,
            // then by definition it puts us in a reject state, and therefore this
            // path is dead. there cannot be any higher transitions. backtrack.
            if (c++ == 0xff)
                return false;
        }

        seekBytesRef.SetLength(position);
        SetVisited(state);
        int numTransitions = transitionAccessor.GetNumTransitions(state);
        transitionAccessor.InitTransition(state, transition);
        for (int i = 0; i < numTransitions; i++)
        {
            transitionAccessor.GetNextTransition(transition);
            if (transition.max >= c)
            {
                int nextChar = Math.Max(c, transition.min);
                // append either the next sequential char, or the minimum transition
                seekBytesRef.Append((byte)nextChar);
                state = transition.dest;
                /*
                 * as long as is possible, continue down the minimal path in
                 * lexicographic order. if a loop or accept state is encountered, stop.
                 */
                while (!IsVisited(state) && !byteRunnable.IsAccept(state))
                {
                    SetVisited(state);
                    /*
                     * Note: we work with a DFA with no transitions to dead states.
                     * so the below is ok, if it is not an accept state,
                     * then there MUST be at least one transition.
                     */
                    transitionAccessor.InitTransition(state, transition);
                    transitionAccessor.GetNextTransition(transition);
                    state = transition.dest;
                    // append the minimum transition
                    seekBytesRef.Append((byte)transition.min);
                    // we found a loop, record it for faster enumeration
                    if (!linear && IsVisited(state))
                    {
                        SetLinear(seekBytesRef.Length() - 1);
                    }
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Attempts to backtrack thru the string after encountering a dead end at some given position.
    /// Returns false if no more possible strings can match.
    /// </summary>
    /// <param name="position">current position in the input String</param>
    /// <returns><c>position &gt;= 0</c> if more possible solutions exist for the DFA</returns>
    private int Backtrack(int position)
    {
        while (position-- > 0)
        {
            int nextChar = seekBytesRef.ByteAt(position) & 0xff;
            // if a character is 0xff it's a dead-end too,
            // because there is no higher character in binary sort order.
            if (nextChar++ != 0xff)
            {
                seekBytesRef.SetByteAt(position, (byte)nextChar);
                seekBytesRef.SetLength(position + 1);
                return position;
            }
        }

        return -1; /* all solutions exhausted */
    }
}

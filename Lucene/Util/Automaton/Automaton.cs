using System.Text;
using Lucene.Internal.Hppc;

namespace Lucene.Util.Automaton;

/// <summary>
/// Represents an automaton and all its states and transitions. States are integers and must be
/// created using <c>CreateState</c>. Mark a state as an accept state using <c>SetAccept</c>. Add
/// transitions using <c>AddTransition</c>. Each state must have all of its transitions added at
/// once; if this is too restrictive then use <see cref="Lucene.Util.Automaton.Automaton.Builder"/> instead. State 0 is always
/// the initial state. Once a state is finished, either because you've starting adding transitions to
/// another state or you call <c>FinishState</c>, then that states transitions are sorted (first by
/// min, then max, then dest) and reduced (transitions with adjacent labels going to the same dest
/// are combined).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Automaton : IAccountable, ITransitionAccessor
{
    /// <summary>
    /// Where we next write to the int[] states; this increments by 2 for each added state because we
    /// pack a pointer to the transitions array and a count of how many transitions leave the state.
    /// </summary>
    private int nextState;
    /// <summary>
    /// Where we next write to in int[] transitions; this increments by 3 for each added transition
    /// because we pack min, max, dest in sequence.
    /// </summary>
    private int nextTransition;
    /// <summary>
    /// Current state we are adding transitions to; the caller must add all transitions for this state
    /// before moving onto another state.
    /// </summary>
    private int curState = -1;
    /// <summary>
    /// Index in the transitions array, where this states leaving transitions are stored, or -1 if this
    /// state has not added any transitions yet, followed by number of transitions.
    /// </summary>
    private int[] states;
    private readonly JavaBitSet isAccept;
    /// <summary>
    /// Holds toState, min, max for each transition.
    /// </summary>
    private int[] transitions;
    /// <summary>
    /// True if no state has two transitions leaving with the same label.
    /// </summary>
    private bool deterministic = true;
    /// <summary>
    /// Sole constructor; creates an automaton with no states.
    /// </summary>
    public Automaton() : this(2, 2)
    {
    }

    /// <summary>
    /// Constructor which creates an automaton with enough space for the given number of states and
    /// transitions.
    /// </summary>
    /// <param name = "numStates">Number of states.</param>
    /// <param name = "numTransitions">Number of transitions.</param>
    public Automaton(int numStates, int numTransitions)
    {
        states = new int[numStates * 2];
        isAccept = new JavaBitSet(numStates);
        transitions = new int[numTransitions * 3];
        destMinMaxSorter = new AnonymousInPlaceMergeSorter(this);
        minMaxDestSorter = new AnonymousInPlaceMergeSorter1(this);
    }

    /// <summary>
    /// Create a new state.
    /// </summary>
    public virtual int CreateState()
    {
        GrowStates();
        int state = nextState / 2;
        states[nextState] = -1;
        nextState += 2;
        return state;
    }

    /// <summary>
    /// Set or clear this state as an accept state.
    /// </summary>
    public virtual void SetAccept(int state, bool accept)
    {
        Objects.CheckIndex(state, GetNumStates());
        isAccept[state] = accept;
    }

    /// <summary>
    /// Sugar to get all transitions for all states. This is object-heavy; it's better to iterate state
    /// by state instead.
    /// </summary>
    public virtual Transition[][] GetSortedTransitions()
    {
        int numStates = GetNumStates();
        Transition[][] transitions = new Transition[numStates][];
        for (int s = 0; s < numStates; s++)
        {
            int numTransitions = GetNumTransitions(s);
            transitions[s] = new Transition[numTransitions];
            for (int t = 0; t < numTransitions; t++)
            {
                Transition transition = new Transition();
                GetTransition(s, t, transition);
                transitions[s][t] = transition;
            }
        }

        return transitions;
    }

    /// <summary>
    /// <para>
    /// Returns accept states. If the bit is set then that state is an accept state.
    /// </para>
    /// <para>
    /// expert: Use <see cref="IsAccept(int)"/> instead, unless you really need to scan bits.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release. This method signature may change in the future</remarks>
    public virtual JavaBitSet GetAcceptStates()
    {
        return isAccept;
    }

    /// <summary>
    /// Returns true if this state is an accept state.
    /// </summary>
    public virtual bool IsAccept(int state)
    {
        return isAccept[state];
    }

    /// <summary>
    /// Add a new transition with min = max = label.
    /// </summary>
    public virtual void AddTransition(int source, int dest, int label)
    {
        AddTransition(source, dest, label, label);
    }

    /// <summary>
    /// Add a new transition with the specified source, dest, min, max.
    /// </summary>
    public virtual void AddTransition(int source, int dest, int min, int max)
    {
        if (Asserts.Enabled && !(nextTransition % 3 == 0))
            throw new InvalidOperationException("nextTransition%3==0");
        int bounds = nextState / 2;
        Objects.CheckIndex(source, bounds);
        Objects.CheckIndex(dest, bounds);
        GrowTransitions();
        if (curState != source)
        {
            if (curState != -1)
            {
                FinishCurrentState();
            }

            // Move to next source:
            curState = source;
            if (states[2 * curState] != -1)
            {
                throw new InvalidOperationException("from state (" + source + ") already had transitions added");
            }

            if (Asserts.Enabled && !(states[2 * curState + 1] == 0))
                throw new InvalidOperationException("states[2*curState+1]==0");
            states[2 * curState] = nextTransition;
        }

        transitions[nextTransition++] = dest;
        transitions[nextTransition++] = min;
        transitions[nextTransition++] = max;
        // Increment transition count for this state
        states[2 * curState + 1]++;
    }

    /// <summary>
    /// Add a [virtual] epsilon transition between source and dest. Dest state must already have all
    /// transitions added because this method simply copies those same transitions over to source.
    /// </summary>
    public virtual void AddEpsilon(int source, int dest)
    {
        Transition t = new Transition();
        int count = InitTransition(dest, t);
        for (int i = 0; i < count; i++)
        {
            GetNextTransition(t);
            AddTransition(source, t.dest, t.min, t.max);
        }

        if (IsAccept(dest))
        {
            SetAccept(source, true);
        }
    }

    /// <summary>
    /// Copies over all states/transitions from other. The states numbers are sequentially assigned
    /// (appended).
    /// </summary>
    public virtual void Copy(Automaton other)
    {
        // Bulk copy and then fixup the state pointers:
        int stateOffset = GetNumStates();
        states = ArrayUtil.Grow(states, nextState + other.nextState);
        Array.Copy(other.states, 0, states, nextState, other.nextState);
        for (int i = 0; i < other.nextState; i += 2)
        {
            if (states[nextState + i] != -1)
            {
                states[nextState + i] += nextTransition;
            }
        }

        nextState += other.nextState;
        int otherNumStates = other.GetNumStates();
        JavaBitSet otherAcceptStates = other.GetAcceptStates();
        int state = 0;
        while (state < otherNumStates && (state = otherAcceptStates.NextSetBit(state)) != -1)
        {
            SetAccept(stateOffset + state, true);
            state++;
        }

        // Bulk copy and then fixup dest for each transition:
        transitions = ArrayUtil.Grow(transitions, nextTransition + other.nextTransition);
        Array.Copy(other.transitions, 0, transitions, nextTransition, other.nextTransition);
        for (int i = 0; i < other.nextTransition; i += 3)
        {
            transitions[nextTransition + i] += stateOffset;
        }

        nextTransition += other.nextTransition;
        if (other.deterministic == false)
        {
            deterministic = false;
        }
    }

    /// <summary>
    /// Freezes the last state, sorting and reducing the transitions.
    /// </summary>
    private void FinishCurrentState()
    {
        int numTransitions = states[2 * curState + 1];
        if (Asserts.Enabled && !(numTransitions > 0))
            throw new InvalidOperationException("numTransitions>0");
        int offset = states[2 * curState];
        int start = offset / 3;
        destMinMaxSorter.Sort(start, (int)(start + numTransitions));
        // Reduce any "adjacent" transitions:
        int upto = 0;
        int min = -1;
        int max = -1;
        int dest = -1;
        for (int i = 0; i < numTransitions; i++)
        {
            int tDest = transitions[offset + 3 * i];
            int tMin = transitions[offset + 3 * i + 1];
            int tMax = transitions[offset + 3 * i + 2];
            if (dest == tDest)
            {
                if (tMin <= max + 1)
                {
                    if (tMax > max)
                    {
                        max = tMax;
                    }
                }
                else
                {
                    if (dest != -1)
                    {
                        transitions[offset + 3 * upto] = dest;
                        transitions[offset + 3 * upto + 1] = min;
                        transitions[offset + 3 * upto + 2] = max;
                        upto++;
                    }

                    min = tMin;
                    max = tMax;
                }
            }
            else
            {
                if (dest != -1)
                {
                    transitions[offset + 3 * upto] = dest;
                    transitions[offset + 3 * upto + 1] = min;
                    transitions[offset + 3 * upto + 2] = max;
                    upto++;
                }

                dest = tDest;
                min = tMin;
                max = tMax;
            }
        }

        if (dest != -1)
        {
            // Last transition
            transitions[offset + 3 * upto] = dest;
            transitions[offset + 3 * upto + 1] = min;
            transitions[offset + 3 * upto + 2] = max;
            upto++;
        }

        nextTransition -= (numTransitions - upto) * 3;
        states[2 * curState + 1] = upto;
        // Sort transitions by min/max/dest:
        minMaxDestSorter.Sort(start, start + upto);
        if (deterministic && upto > 1)
        {
            int lastMax = transitions[offset + 2];
            for (int i = 1; i < upto; i++)
            {
                min = transitions[offset + 3 * i + 1];
                if (min <= lastMax)
                {
                    deterministic = false;
                    break;
                }

                lastMax = transitions[offset + 3 * i + 2];
            }
        }
    }

    /// <summary>
    /// Returns true if this automaton is deterministic (for ever state there is only one transition
    /// for each label).
    /// </summary>
    public virtual bool IsDeterministic()
    {
        return deterministic;
    }

    /// <summary>
    /// Finishes the current state; call this once you are done adding transitions for a state. This is
    /// automatically called if you start adding transitions to a new source state, but for the last
    /// state you add you need to this method yourself.
    /// </summary>
    public virtual void FinishState()
    {
        if (curState != -1)
        {
            FinishCurrentState();
            curState = -1;
        }
    }

    // TODO: add finish() to shrink wrap the arrays?
    /// <summary>
    /// How many states this automaton has.
    /// </summary>
    public virtual int GetNumStates()
    {
        return nextState / 2;
    }

    /// <summary>
    /// How many transitions this automaton has.
    /// </summary>
    public virtual int GetNumTransitions()
    {
        return nextTransition / 3;
    }

    public virtual int GetNumTransitions(int state)
    {
        if (Asserts.Enabled && !(state >= 0))
            throw new InvalidOperationException("state>=0");
        if (Asserts.Enabled && !(state < GetNumStates()))
            throw new InvalidOperationException("state<GetNumStates()");
        int count = states[2 * state + 1];
        if (count == -1)
        {
            return 0;
        }
        else
        {
            return count;
        }
    }

    private void GrowStates()
    {
        if (nextState + 2 > states.Length)
        {
            states = ArrayUtil.Grow(states, nextState + 2);
        }
    }

    private void GrowTransitions()
    {
        if (nextTransition + 3 > transitions.Length)
        {
            transitions = ArrayUtil.Grow(transitions, nextTransition + 3);
        }
    }

    /// <summary>
    /// Sorts transitions by dest, ascending, then min label ascending, then max label ascending
    /// </summary>
    private readonly Sorter destMinMaxSorter;
    private sealed class AnonymousInPlaceMergeSorter : InPlaceMergeSorter
    {
        int[] transitions;
        public override void Sort(int from, int to)
        {
            transitions = this.pclass.transitions;
            base.Sort(from, to);
        }

        private void SwapOne(int i, int j)
        {
            int x = this.pclass.transitions[i];
            this.pclass.transitions[i] = this.pclass.transitions[j];
            this.pclass.transitions[j] = x;
        }

        protected override void Swap(int i, int j)
        {
            int iStart = 3 * i;
            int jStart = 3 * j;

            (
                transitions[iStart], transitions[jStart],
                transitions[iStart + 1], transitions[jStart + 1],
                transitions[iStart + 2], transitions[jStart + 2]
             )
                = (
                transitions[jStart], transitions[iStart],
                transitions[jStart + 1], transitions[iStart + 1],
                transitions[jStart + 2], transitions[iStart + 2]
            );
            //SwapOne(iStart, jStart);
            //SwapOne(iStart + 1, jStart + 1);
            //SwapOne(iStart + 2, jStart + 2);
        }

        protected override int Compare(int i, int j)
        {
            int iStart = 3 * i;
            int jStart = 3 * j;
            // First dest:
            int iDest = transitions[iStart];
            int jDest = transitions[jStart];
            if (iDest < jDest)
            {
                return -1;
            }
            else if (iDest > jDest)
            {
                return 1;
            }

            // Then min:
            int iMin = transitions[iStart + 1];
            int jMin = transitions[jStart + 1];
            if (iMin < jMin)
            {
                return -1;
            }
            else if (iMin > jMin)
            {
                return 1;
            }

            // Then max:
            int iMax = transitions[iStart + 2];
            int jMax = transitions[jStart + 2];
            if (iMax < jMax)
            {
                return -1;
            }
            else if (iMax > jMax)
            {
                return 1;
            }

            return 0;
        }

        private readonly Automaton pclass;
        public AnonymousInPlaceMergeSorter(Automaton pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Sorts transitions by min label, ascending, then max label ascending, then dest ascending
    /// </summary>
    private readonly Sorter minMaxDestSorter;
    private sealed class AnonymousInPlaceMergeSorter1 : InPlaceMergeSorter
    {
        int[] transitions;
        public override void Sort(int from, int to)
        {
            transitions = this.pclass.transitions;
            base.Sort(from, to);
        }

        private void SwapOne(int i, int j)
        {
            int x = this.pclass.transitions[i];
            this.pclass.transitions[i] = this.pclass.transitions[j];
            this.pclass.transitions[j] = x;
        }

        protected override void Swap(int i, int j)
        {
            int iStart = 3 * i;
            int jStart = 3 * j;
            (
                transitions[iStart], transitions[jStart],
                transitions[iStart + 1], transitions[jStart + 1],
                transitions[iStart + 2], transitions[jStart + 2]
             )
                = (
                transitions[jStart], transitions[iStart],
                transitions[jStart + 1], transitions[iStart + 1],
                transitions[jStart + 2], transitions[iStart + 2]
            );
            //SwapOne(iStart, jStart);
            //SwapOne(iStart + 1, jStart + 1);
            //SwapOne(iStart + 2, jStart + 2);
        }

        protected override int Compare(int i, int j)
        {
            int iStart = 3 * i;
            int jStart = 3 * j;
            // First min:
            int iMin = transitions[iStart + 1];
            int jMin = transitions[jStart + 1];
            if (iMin < jMin)
            {
                return -1;
            }
            else if (iMin > jMin)
            {
                return 1;
            }

            // Then max:
            int iMax = transitions[iStart + 2];
            int jMax = transitions[jStart + 2];
            if (iMax < jMax)
            {
                return -1;
            }
            else if (iMax > jMax)
            {
                return 1;
            }

            // Then dest:
            int iDest = transitions[iStart];
            int jDest = transitions[jStart];
            if (iDest < jDest)
            {
                return -1;
            }
            else if (iDest > jDest)
            {
                return 1;
            }

            return 0;
        }

        private readonly Automaton pclass;
        public AnonymousInPlaceMergeSorter1(Automaton pclass)
        {
            this.pclass = pclass;
        }
    }

    public virtual int InitTransition(int state, Transition t)
    {
        if (Asserts.Enabled && !(state < nextState / 2))
            throw new InvalidOperationException("state=" + state + " nextState=" + nextState);
        t.source = state;
        t.transitionUpto = states[2 * state];
        return GetNumTransitions(state);
    }

    public virtual void GetNextTransition(Transition t)
    {
        // Make sure there is still a transition left:
        if (Asserts.Enabled && !((t.transitionUpto + 3 - states[2 * t.source]) <= 3 * states[2 * t.source + 1]))
            throw new InvalidOperationException("(t.transitionUpto+3-states[2*t.source])<=3*states[2*t.source+1]");
        // Make sure transitions are in fact sorted:
        if (Asserts.Enabled && !TransitionSorted(t))
            throw new InvalidOperationException("TransitionSorted(t)");
        t.dest = transitions[t.transitionUpto++];
        t.min = transitions[t.transitionUpto++];
        t.max = transitions[t.transitionUpto++];
    }

    private bool TransitionSorted(Transition t)
    {
        int upto = t.transitionUpto;
        if (upto == states[2 * t.source])
        {
            // Transition isn't initialized yet (this is the first transition); don't check:
            return true;
        }

        int nextDest = transitions[upto];
        int nextMin = transitions[upto + 1];
        int nextMax = transitions[upto + 2];
        if (nextMin > t.min)
        {
            return true;
        }
        else if (nextMin < t.min)
        {
            return false;
        }

        // Min is equal, now test max:
        if (nextMax > t.max)
        {
            return true;
        }
        else if (nextMax < t.max)
        {
            return false;
        }

        // Max is also equal, now test dest:
        if (nextDest > t.dest)
        {
            return true;
        }
        else if (nextDest < t.dest)
        {
            return false;
        }

        // We should never see fully equal transitions here:
        return false;
    }

    public virtual void GetTransition(int state, int index, Transition t)
    {
        int i = states[2 * state] + 3 * index;
        t.source = state;
        t.dest = transitions[i++];
        t.min = transitions[i++];
        t.max = transitions[i++];
    }

    internal static void AppendCharString(int c, StringBuilder b)
    {
        if (c >= 0x21 && c <= 0x7e && c != '\\' && c != '"')
            b.AppendCodePoint(c);
        else
        {
            b.Append("\\\\U");
            string s = Integer.ToHexString(c);
            if (c < 0x10)
                b.Append("0000000").Append(s);
            else if (c < 0x100)
                b.Append("000000").Append(s);
            else if (c < 0x1000)
                b.Append("00000").Append(s);
            else if (c < 0x10000)
                b.Append("0000").Append(s);
            else if (c < 0x100000)
                b.Append("000").Append(s);
            else if (c < 0x1000000)
                b.Append("00").Append(s);
            else if (c < 0x10000000)
                b.Append("0").Append(s);
            else
                b.Append(s);
        }
    }

    /*
     public void writeDot(String fileName) {
     if (fileName.indexOf('/') == -1) {
     fileName = "/l/la/lucene/core/" + fileName + ".dot";
     }
     try {
     PrintWriter pw = new PrintWriter(fileName);
     pw.println(toDot());
     pw.close();
     } catch (IOException ioe) {
     throw new RuntimeException(ioe);
     }
     }
     */
    /// <summary>
    /// Returns the dot (graphviz) representation of this automaton. This is extremely useful for
    /// visualizing the automaton.
    /// </summary>
    public virtual string ToDot()
    {
        StringBuilder b = new StringBuilder();
        b.Append("digraph Automaton {\n");
        b.Append("  rankdir = LR\n");
        b.Append("  node [width=0.2, height=0.2, fontsize=8]\n");
        int numStates = GetNumStates();
        if (numStates > 0)
        {
            b.Append("  initial [shape=plaintext,label=\"\"]\n");
            b.Append("  initial -> 0\n");
        }

        Transition t = new Transition();
        for (int state = 0; state < numStates; state++)
        {
            b.Append("  ");
            b.Append(state);
            if (IsAccept(state))
            {
                b.Append(" [shape=doublecircle,label=\"").Append(state).Append("\"]\n");
            }
            else
            {
                b.Append(" [shape=circle,label=\"").Append(state).Append("\"]\n");
            }

            int numTransitions = InitTransition(state, t);
            // System.out.println("toDot: state " + state + " has " + numTransitions + " transitions;
            // t.nextTrans=" + t.transitionUpto);
            for (int i = 0; i < numTransitions; i++)
            {
                GetNextTransition(t);
                // System.out.println("  t.nextTrans=" + t.transitionUpto + " t=" + t);
                if (Asserts.Enabled && !(t.max >= t.min))
                    throw new InvalidOperationException("t.max>=t.min");
                b.Append("  ");
                b.Append(state);
                b.Append(" -> ");
                b.Append(t.dest);
                b.Append(" [label=\"");
                AppendCharString(t.min, b);
                if (t.max != t.min)
                {
                    b.Append('-');
                    AppendCharString(t.max, b);
                }

                b.Append("\"]\n"); // System.out.println("  t=" + t);
            }
        }

        b.Append('}');
        return b.ToString();
    }

    /// <summary>
    /// Returns sorted array of all interval start points.
    /// </summary>
    public virtual int[] GetStartPoints()
    {
        IntHashSet pointset = new IntHashSet();
        pointset.Add(Character.MinCodePoint);
        // System.out.println("getStartPoints");
        for (int s = 0; s < nextState; s += 2)
        {
            int trans = states[s];
            int limit = trans + 3 * states[s + 1];
            // System.out.println("  state=" + (s/2) + " trans=" + trans + " limit=" + limit);
            while (trans < limit)
            {
                int min = transitions[trans + 1];
                int max = transitions[trans + 2];
                // System.out.println("    min=" + min);
                pointset.Add(min);
                if (max < Character.MaxCodePoint)
                {
                    pointset.Add(max + 1);
                }

                trans += 3;
            }
        }

        int[] points = pointset.ToArray();
        Arrays.Sort(points);
        return points;
    }

    /// <summary>
    /// Performs lookup in transitions, assuming determinism.
    /// </summary>
    /// <param name = "state">starting state</param>
    /// <param name = "label">codepoint to look up</param>
    /// <returns>destination state, -1 if no matching outgoing transition</returns>
    public virtual int Step(int state, int label)
    {
        return Next(state, 0, label, null);
    }

    /// <summary>
    /// <para>
    /// Looks for the next transition that matches the provided label, assuming determinism.
    /// </para>
    /// <para>
    /// This method is similar to <see cref="Step(int, int)"/> but is used more efficiently when
    /// iterating over multiple transitions from the same source state. It keeps the latest reached
    /// transition index in <c>transition.transitionUpto</c> so the next call to this method can
    /// continue from there instead of restarting from the first transition.
    /// </para>
    /// </summary>
    /// <param name="transition">The transition to start the lookup from (inclusive, using its <c>Transition.Source</c> and <c>Transition.TransitionUpto</c>). It is updated with the matched
    ///     transition; or with <c>Transition.Dest</c> = -1 if no match.</param>
    /// <param name="label">The codepoint to look up.</param>
    /// <returns>The destination state; or -1 if no matching outgoing transition.</returns>
    public virtual int Next(Transition transition, int label)
    {
        return Next(transition.source, transition.transitionUpto, label, transition);
    }

    /// <summary>
    /// Looks for the next transition that matches the provided label, assuming determinism.
    /// </summary>
    /// <param name = "state">The source state.</param>
    /// <param name = "fromTransitionIndex">The transition index to start the lookup from (inclusive); negative
    ///     interpreted as 0.</param>
    /// <param name = "label">The codepoint to look up.</param>
    /// <param name = "transition">The output transition to update with the matching transition; or null for no
    ///     update.</param>
    /// <returns>The destination state; or -1 if no matching outgoing transition.</returns>
    private int Next(int state, int fromTransitionIndex, int label, Transition transition)
    {
        if (Asserts.Enabled && !(state >= 0))
            throw new InvalidOperationException("state>=0");
        if (Asserts.Enabled && !(label >= 0))
            throw new InvalidOperationException("label>=0");
        int stateIndex = 2 * state;
        int firstTransitionIndex = states[stateIndex];
        int numTransitions = states[stateIndex + 1];
        // Since transitions are sorted,
        // binary search the transition for which label is within [minLabel, maxLabel].
        int low = Math.Max(fromTransitionIndex, 0);
        int high = numTransitions - 1;
        while (low <= high)
        {
            int mid = (low + high) >>> 1;
            int transitionIndex = firstTransitionIndex + 3 * mid;
            int minLabel = transitions[transitionIndex + 1];
            if (minLabel > label)
            {
                high = mid - 1;
            }
            else
            {
                int maxLabel = transitions[transitionIndex + 2];
                if (maxLabel < label)
                {
                    low = mid + 1;
                }
                else
                {
                    int trdestState = transitions[transitionIndex];
                    if (transition != null)
                    {
                        transition.dest = trdestState;
                        transition.min = minLabel;
                        transition.max = maxLabel;
                        transition.transitionUpto = mid;
                    }

                    return trdestState;
                }
            }
        }

        int destState = -1;
        if (transition != null)
        {
            transition.dest = destState;
            transition.transitionUpto = low;
        }

        return destState;
    }

    public override int GetHashCode()
    {
        int result = 1;
        result = 31 * result + nextState;
        result = 31 * result + nextTransition;
        result = 31 * result + (deterministic ? 1231 : 1237);
        result = 31 * result + isAccept.GetHashCode();
        for (int i = 0; i < nextState; i++)
        {
            result = 31 * result + states[i];
        }

        for (int i = 0; i < nextTransition; i++)
        {
            result = 31 * result + transitions[i];
        }

        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        Automaton other = (Automaton)obj;
        return nextState == other.nextState && nextTransition == other.nextTransition && deterministic == other.deterministic && isAccept.Equals(other.isAccept) && Arrays.Equals(states, 0, nextState, other.states, 0, other.nextState) && Arrays.Equals(transitions, 0, nextTransition, other.transitions, 0, other.nextTransition);
    }

    /// <summary>
    /// Records new states and transitions and then <c>Finish</c> creates the <see cref="Lucene.Util.Automaton.Automaton"/>. Use
    /// this when you cannot create the Automaton directly because it's too restrictive to have to add
    /// all transitions leaving each state at once.
    /// </summary>
    public class Builder
    {
        private int nextState = 0;
        private readonly JavaBitSet isAccept;
        private int[] transitions;
        private int nextTransition = 0;
        /// <summary>
        /// Default constructor, pre-allocating for 16 states and transitions.
        /// </summary>
        public Builder() : this(16, 16)
        {
        }

        /// <summary>
        /// Constructor which creates a builder with enough space for the given number of states and
        /// transitions.
        /// </summary>
        /// <param name = "numStates">Number of states.</param>
        /// <param name = "numTransitions">Number of transitions.</param>
        public Builder(int numStates, int numTransitions)
        {
            isAccept = new JavaBitSet(numStates);
            transitions = new int[numTransitions * 4];
            sorter = new AnonymousInPlaceMergeSorter2(this);
        }

        /// <summary>
        /// Add a new transition with min = max = label.
        /// </summary>
        public virtual void AddTransition(int source, int dest, int label)
        {
            AddTransition(source, dest, label, label);
        }

        /// <summary>
        /// Add a new transition with the specified source, dest, min, max.
        /// </summary>
        public virtual void AddTransition(int source, int dest, int min, int max)
        {
            if (transitions.Length < nextTransition + 4)
            {
                transitions = ArrayUtil.Grow(transitions, nextTransition + 4);
            }

            transitions[nextTransition++] = source;
            transitions[nextTransition++] = dest;
            transitions[nextTransition++] = min;
            transitions[nextTransition++] = max;
        }

        /// <summary>
        /// Add a [virtual] epsilon transition between source and dest. Dest state must already have all
        /// transitions added because this method simply copies those same transitions over to source.
        /// </summary>
        public virtual void AddEpsilon(int source, int dest)
        {
            for (int upto = 0; upto < nextTransition; upto += 4)
            {
                if (transitions[upto] == dest)
                {
                    AddTransition(source, transitions[upto + 1], transitions[upto + 2], transitions[upto + 3]);
                }
            }

            if (IsAccept(dest))
            {
                SetAccept(source, true);
            }
        }

        /// <summary>
        /// Sorts transitions first then min label ascending, then max label ascending, then dest
        /// ascending
        /// </summary>
        private readonly Sorter sorter;
        private sealed class AnonymousInPlaceMergeSorter2 : InPlaceMergeSorter
        {
            int[] transitions;
            public override void Sort(int from, int to)
            {
                transitions = this.pclass.transitions;
                base.Sort(from, to);
            }

            private void SwapOne(int i, int j)
            {
                int x = transitions[i];
                transitions[i] = transitions[j];
                transitions[j] = x;
            }

            protected override void Swap(int i, int j)
            {
                //int iStart = 4 * i;
                int iStart = i << 2;
                //int jStart = 4 * j;
                int jStart = j << 2;
                (
                    transitions[iStart], transitions[jStart],
                    transitions[iStart + 1], transitions[jStart + 1],
                    transitions[iStart + 2], transitions[jStart + 2],
                    transitions[iStart + 3], transitions[jStart + 3]
                 )
                    = (
                    transitions[jStart], transitions[iStart],
                    transitions[jStart + 1], transitions[iStart + 1],
                    transitions[jStart + 2], transitions[iStart + 2],
                    transitions[jStart + 3], transitions[iStart + 3]
                );
                //SwapOne(iStart, jStart);
                //SwapOne(iStart + 1, jStart + 1);
                //SwapOne(iStart + 2, jStart + 2);
                //SwapOne(iStart + 3, jStart + 3);
            }

            protected override int Compare(int i, int j)
            {
                //int iStart = 4 * i;
                int iStart = i << 2;
                //int jStart = 4 * j;
                int jStart = j << 2;
                // First src:
                int iSrc = transitions[iStart];
                int jSrc = transitions[jStart];
                if (iSrc < jSrc)
                {
                    return -1;
                }
                else if (iSrc > jSrc)
                {
                    return 1;
                }

                // Then min:
                int iMin = transitions[iStart + 2];
                int jMin = transitions[jStart + 2];
                if (iMin < jMin)
                {
                    return -1;
                }
                else if (iMin > jMin)
                {
                    return 1;
                }

                // Then max:
                int iMax = transitions[iStart + 3];
                int jMax = transitions[jStart + 3];
                if (iMax < jMax)
                {
                    return -1;
                }
                else if (iMax > jMax)
                {
                    return 1;
                }

                // First dest:
                int iDest = transitions[iStart + 1];
                int jDest = transitions[jStart + 1];
                if (iDest < jDest)
                {
                    return -1;
                }
                else if (iDest > jDest)
                {
                    return 1;
                }

                return 0;
            }

            private readonly Builder pclass;
            public AnonymousInPlaceMergeSorter2(Builder pclass)
            {
                this.pclass = pclass;
            }
        }

        /// <summary>
        /// Compiles all added states and transitions into a new <c>Automaton</c> and returns it.
        /// </summary>
        public virtual Automaton Finish()
        {
            // Create automaton with the correct size.
            int numStates = nextState;
            int numTransitions = nextTransition / 4;
            Automaton a = new Automaton(numStates, numTransitions);
            // Create all states.
            for (int state = 0; state < numStates; state++)
            {
                a.CreateState();
                a.SetAccept(state, IsAccept(state));
            }

            // Create all transitions
            sorter.Sort(0, numTransitions);
            for (int upto = 0; upto < nextTransition; upto += 4)
            {
                a.AddTransition(transitions[upto], transitions[upto + 1], transitions[upto + 2], transitions[upto + 3]);
            }

            a.FinishState();
            return a;
        }

        /// <summary>
        /// Create a new state.
        /// </summary>
        public virtual int CreateState()
        {
            return nextState++;
        }

        /// <summary>
        /// Set or clear this state as an accept state.
        /// </summary>
        public virtual void SetAccept(int state, bool accept)
        {
            Objects.CheckIndex(state, GetNumStates());
            this.isAccept[state] = accept;
        }

        /// <summary>
        /// Returns true if this state is an accept state.
        /// </summary>
        public virtual bool IsAccept(int state)
        {
            return this.isAccept[state];
        }

        /// <summary>
        /// How many states this automaton has.
        /// </summary>
        public virtual int GetNumStates()
        {
            return nextState;
        }

        /// <summary>
        /// Copies over all states/transitions from other.
        /// </summary>
        public virtual void Copy(Automaton other)
        {
            int offset = GetNumStates();
            int otherNumStates = other.GetNumStates();
            // Copy all states
            CopyStates(other);
            // Copy all transitions
            Transition t = new Transition();
            for (int s = 0; s < otherNumStates; s++)
            {
                int count = other.InitTransition(s, t);
                for (int i = 0; i < count; i++)
                {
                    other.GetNextTransition(t);
                    AddTransition(offset + s, offset + t.dest, t.min, t.max);
                }
            }
        }

        /// <summary>
        /// Copies over all states from other.
        /// </summary>
        public virtual void CopyStates(Automaton other)
        {
            int otherNumStates = other.GetNumStates();
            for (int s = 0; s < otherNumStates; s++)
            {
                int newState = CreateState();
                SetAccept(newState, other.IsAccept(s));
            }
        }
    }

    public virtual long RamBytesUsed()
    {
        // TODO: BitSet RAM usage (isAccept.size()/8) isn't fully accurate...
        return RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.SizeOf(states) + RamUsageEstimator.SizeOf(transitions) + RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + (isAccept.Count() / 8) + RamUsageEstimator.NUM_BYTES_OBJECT_REF + 2L * RamUsageEstimator.NUM_BYTES_OBJECT_REF + 3 * sizeof(int) + 1;
    }
}

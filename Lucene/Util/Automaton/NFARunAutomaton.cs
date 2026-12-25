using Lucene.Internal.Hppc;

namespace Lucene.Util.Automaton;

/// <summary>
/// <para>
/// A RunAutomaton that does not require DFA. It will lazily determinize on-demand, memorizing the
/// generated DFA states that has been explored. This implementation is thread-safe: multiple threads
/// may concurrently step through different (or the same) DFA states.
/// </para>
/// <para>
/// implemented based on: https://swtch.com/~rsc/regexp/regexp1.html
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class NFARunAutomaton : IByteRunnable, ITransitionAccessor, IAccountable
{
    /// <summary>
    /// state ordinal of "no such state"
    /// </summary>
    private static readonly int MISSING = -1;
    private static readonly int NOT_COMPUTED = -2;
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(NFARunAutomaton));
    private readonly Automaton automaton;
    private readonly int[] points;
    // guarded by stateRegistryLock
    private readonly Dictionary<DState, int> dStateToOrd = new Dictionary<DState, int>();
    private readonly object stateRegistryLock = new object();
    private DState[] dStates;
    private readonly int alphabetSize;
    // map from char number to class
    internal readonly int[] classmap;
    /// <summary>
    /// Constructor, assuming alphabet size is the whole Unicode code point space
    /// </summary>
    /// <param name="automaton">incoming automaton, should be NFA, for DFA please use <see cref="RunAutomaton"/> for
    ///     better efficiency</param>
    public NFARunAutomaton(Automaton automaton) : this(automaton, Character.MaxCodePoint + 1)
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="automaton">incoming automaton, should be NFA, for DFA please use <see cref="RunAutomaton"/> *
    ///     for better efficiency</param>
    /// <param name="alphabetSize">alphabet size</param>
    public NFARunAutomaton(Automaton automaton, int alphabetSize)
    {
        this.automaton = automaton;
        points = automaton.GetStartPoints();
        this.alphabetSize = alphabetSize;
        dStates = new DState[10];
        FindDState(new DState(new int[] { 0 }, this));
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
    /// Returns the wrapped NFA automaton.
    /// </summary>
    internal virtual Automaton GetAutomaton()
    {
        return automaton;
    }

    /// <summary>
    /// For a given state and an incoming character (codepoint), return the next state
    /// </summary>
    /// <param name="state">incoming state, should either be 0 or some state that is returned previously by
    ///     this function</param>
    /// <param name="c">codepoint</param>
    /// <returns>the next state or <see cref="MISSING"/> if the transition doesn't exist</returns>
    public virtual int Step(int state, int c)
    {
        DState dState = GetDState(state);
        return Step(dState, c);
    }

    public virtual bool IsAccept(int state)
    {
        return GetDState(state).isAccept;
    }

    /// <summary>
    /// Returns true if this state can accept all remaining suffixes from now on.
    /// </summary>
    /// <param name = "state">the state</param>
    /// <returns>whether this state can accept all remaining suffixes.</returns>
    public bool IsMatchAllSuffix(int state)
    {
        return false;
    }

    public virtual int GetSize()
    {
        lock (stateRegistryLock)
        {
            return dStates.Length;
        }
    }

    /// <summary>
    /// Run through a given codepoint array, return accepted or not, should only be used in test
    /// </summary>
    /// <param name = "s">String represented by an int array</param>
    /// <returns>accept or not</returns>
    internal virtual bool Run(int[] s)
    {
        int p = 0;
        foreach (int c in s)
        {
            p = Step(p, c);
            if (p == MISSING)
                return false;
        }

        return GetDState(p).isAccept;
    }

    /// <summary>
    /// From an existing DFA state, step to next DFA state given character c if the transition is
    /// previously tried then this operation will just use the cached result, otherwise it will call
    /// <see cref="DState.Step(int)"/> to get the next state and cache the result
    /// </summary>
    private int Step(DState dState, int c)
    {
        int charClass = GetCharClass(c);
        return dState.NextState(charClass);
    }

    private DState GetDState(int state)
    {
        lock (stateRegistryLock)
        {
            if (Asserts.Enabled && !(dStates[state] != null))
                throw new InvalidOperationException("dStates[state]!=null");
            return dStates[state];
        }
    }

    /// <summary>
    /// return the ordinal of given DFA state, generate a new ordinal if the given DFA state is a new
    /// one
    /// </summary>
    private int FindDState(DState dState)
    {
        if (dState == null)
        {
            return MISSING;
        }

        lock (stateRegistryLock)
        {
            int ord = dStateToOrd.GetOrDefault(dState, -1);
            if (ord >= 0)
            {
                return ord;
            }

            ord = dStateToOrd.Count;
            dStateToOrd.Put(dState, ord);
            if (Asserts.Enabled && !(ord >= dStates.Length || dStates[ord] == null))
                throw new InvalidOperationException("ord>=dStates.length||dStates[ord]==null");
            if (ord >= dStates.Length)
            {
                dStates = ArrayUtil.Grow(dStates, ord + 1);
            }

            dStates[ord] = dState;
            return ord;
        }
    }

    /// <summary>
    /// Gets character class of given codepoint
    /// </summary>
    internal int GetCharClass(int c)
    {
        if (Asserts.Enabled && !(c < alphabetSize))
            throw new InvalidOperationException("c<alphabetSize");
        if (c < classmap.Length)
        {
            return classmap[c];
        }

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

    public virtual int InitTransition(int state, Transition t)
    {
        DState dState = GetDState(state);
        dState.Determinize();
        t.source = state;
        t.transitionUpto = -1;
        return dState.outgoingTransitions;
    }

    public virtual void GetNextTransition(Transition t)
    {
        DState dState = GetDState(t.source);
        lock (dState)
        {
            dState.Determinize();
            if (Asserts.Enabled && !(t.transitionUpto < points.Length - 1 && t.transitionUpto >= -1))
                throw new InvalidOperationException("t.transitionUpto<points.length-1&&t.transitionUpto>=-1");
            while (dState.transitions[++t.transitionUpto] == MISSING)
            {
            }

            if (Asserts.Enabled && !(dState.transitions[t.transitionUpto] != NOT_COMPUTED))
                throw new InvalidOperationException("dState.transitions[t.transitionUpto]!=NOT_COMPUTED");
            SetTransitionAccordingly(t, dState);
        }
    }

    private void SetTransitionAccordingly(Transition t, DState dState)
    {
        t.dest = dState.transitions[t.transitionUpto];
        t.min = points[t.transitionUpto];
        if (t.transitionUpto == points.Length - 1)
        {
            t.max = alphabetSize - 1;
        }
        else
        {
            t.max = points[t.transitionUpto + 1] - 1;
        }
    }

    public virtual int GetNumTransitions(int state)
    {
        DState dState = GetDState(state);
        dState.Determinize();
        return dState.outgoingTransitions;
    }

    public virtual void GetTransition(int state, int index, Transition t)
    {
        DState dState = GetDState(state);
        lock (dState)
        {
            dState.Determinize();
            int outgoingTransitions = -1;
            t.transitionUpto = -1;
            t.source = state;
            while (outgoingTransitions < index && t.transitionUpto < points.Length - 1)
            {
                if (dState.transitions[++t.transitionUpto] != MISSING)
                {
                    outgoingTransitions++;
                }
            }

            if (Asserts.Enabled && !(outgoingTransitions == index))
                throw new InvalidOperationException("outgoingTransitions==index");
            SetTransitionAccordingly(t, dState);
        }
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(automaton) + RamUsageEstimator.SizeOfObject(points) + RamUsageEstimator.SizeOfMap(dStateToOrd) + RamUsageEstimator.SizeOfObject(dStates) + RamUsageEstimator.SizeOfObject(classmap);
    }

    public override int GetHashCode()
    {
        return automaton.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        NFARunAutomaton other = (NFARunAutomaton)obj;
        return automaton.Equals(other.automaton);
    }

    private class DState : IAccountable
    {
        private readonly int[] nfaStates;
        // this field is lazily init'd when first time caller wants to add a new transition
        internal int[] transitions;
        private readonly int hashCode;
        internal readonly bool isAccept;
        private readonly Transition stepTransition = new Transition();
        private Transition minimalTransition;
        private int computedTransitions;
        internal int outgoingTransitions;
        internal DState(int[] nfaStates, NFARunAutomaton pclass)
        {
            this.pclass = pclass;
            if (Asserts.Enabled && !(nfaStates != null && nfaStates.Length > 0))
                throw new InvalidOperationException("nfaStates!=null&&nfaStates.length>0");
            this.nfaStates = nfaStates;
            int hashCode = nfaStates.Length;
            bool isAccept = false;
            foreach (int s in nfaStates)
            {
                hashCode += BitMixer.Mix(s);
                if (this.pclass.automaton.IsAccept(s))
                {
                    isAccept = true;
                }
            }

            this.isAccept = isAccept;
            this.hashCode = hashCode;
        }

        internal int NextState(int charClass)
        {
            lock (this)
            {
                InitTransitions();
                if (Asserts.Enabled && !(charClass < transitions.Length))
                    throw new InvalidOperationException("charClass<transitions.length");
                if (transitions[charClass] == NOT_COMPUTED)
                {
                    AssignTransition(charClass, this.pclass.FindDState(Step(this.pclass.points[charClass])));
                    // we could potentially update more than one char classes
                    if (minimalTransition != null)
                    {
                        // to the left
                        int cls = charClass;
                        while (cls > 0 && this.pclass.points[--cls] >= minimalTransition.min)
                        {
                            if (Asserts.Enabled && !(transitions[cls] == NOT_COMPUTED || transitions[cls] == transitions[charClass]))
                                throw new InvalidOperationException("transitions[cls]==NOT_COMPUTED||transitions[cls]==transitions[charClass]");
                            AssignTransition(cls, transitions[charClass]);
                        }

                        // to the right
                        cls = charClass;
                        while (cls < this.pclass.points.Length - 1 && this.pclass.points[++cls] <= minimalTransition.max)
                        {
                            if (Asserts.Enabled && !(transitions[cls] == NOT_COMPUTED || transitions[cls] == transitions[charClass]))
                                throw new InvalidOperationException("transitions[cls]==NOT_COMPUTED||transitions[cls]==transitions[charClass]");
                            AssignTransition(cls, transitions[charClass]);
                        }

                        minimalTransition = null;
                    }
                }

                return transitions[charClass];
            }
        }

        private void AssignTransition(int charClass, int dest)
        {
            if (transitions[charClass] == NOT_COMPUTED)
            {
                computedTransitions++;
                transitions[charClass] = dest;
                if (transitions[charClass] != MISSING)
                {
                    outgoingTransitions++;
                }
            }
        }

        /// <summary>
        /// given a list of NFA states and a character c, compute the output list of NFA state which is
        /// wrapped as a DFA state
        /// </summary>
        private DState Step(int c)
        {
            StateSet statesSet = new StateSet(5);
            int numTransitions;
            int left = -1, right = this.pclass.alphabetSize;
            foreach (int nfaState in nfaStates)
            {
                numTransitions = this.pclass.automaton.InitTransition(nfaState, stepTransition);
                // TODO: binary search should be faster, since transitions are sorted
                for (int i = 0; i < numTransitions; i++)
                {
                    this.pclass.automaton.GetNextTransition(stepTransition);
                    if (stepTransition.min <= c && stepTransition.max >= c)
                    {
                        statesSet.Incr(stepTransition.dest);
                        left = Math.Max(stepTransition.min, left);
                        right = Math.Min(stepTransition.max, right);
                    }

                    if (stepTransition.max < c)
                    {
                        left = Math.Max(stepTransition.max + 1, left);
                    }

                    if (stepTransition.min > c)
                    {
                        right = Math.Min(stepTransition.min - 1, right);
                        // transitions in automaton are sorted
                        break;
                    }
                }
            }

            if (statesSet.Size() == 0)
            {
                return null;
            }

            minimalTransition = new Transition();
            minimalTransition.min = left;
            minimalTransition.max = right;
            return new DState(statesSet.GetArray(), this.pclass);
        }

        // determinize this state only
        internal void Determinize()
        {
            lock (this)
            {
                if (transitions != null && computedTransitions == transitions.Length)
                {
                    // already determinized
                    return;
                }

                InitTransitions();
                // Mostly forked from Operations.determinize
                Operations.PointTransitionSet transitionSet = new Operations.PointTransitionSet();
                StateSet statesSet = new StateSet(5);
                transitionSet.Reset();
                foreach (int nfaState in nfaStates)
                {
                    int numTransitions = this.pclass.automaton.InitTransition(nfaState, stepTransition);
                    for (int i = 0; i < numTransitions; i++)
                    {
                        this.pclass.automaton.GetNextTransition(stepTransition);
                        transitionSet.Add(stepTransition);
                    }
                }

                if (transitionSet.count == 0)
                {
                    // no outgoing transitions
                    Arrays.Fill(transitions, MISSING);
                    computedTransitions = transitions.Length;
                    return;
                }

                transitionSet.Sort(); // TODO: could use a PQ (heap) instead, since transitions for each state are
                // sorted
                statesSet.Reset();
                int lastPoint = -1;
                int charClass = 0;
                for (int i = 0; i < transitionSet.count; i++)
                {
                    int point = transitionSet.points[i].point;
                    if (statesSet.Size() > 0)
                    {
                        if (Asserts.Enabled && !(lastPoint != -1))
                            throw new InvalidOperationException("lastPoint!=-1");
                        int ord = this.pclass.FindDState(new DState(statesSet.GetArray(), this.pclass));
                        while (charClass < this.pclass.points.Length && this.pclass.points[charClass] < lastPoint)
                        {
                            AssignTransition(charClass++, MISSING);
                        }

                        if (Asserts.Enabled && !(charClass == this.pclass.points.Length || this.pclass.points[charClass] == lastPoint))
                            throw new InvalidOperationException("charClass==points.length||points[charClass]==lastPoint");
                        while (charClass < this.pclass.points.Length && this.pclass.points[charClass] < point)
                        {
                            if (Asserts.Enabled && !(transitions[charClass] == NOT_COMPUTED || transitions[charClass] == ord))
                                throw new InvalidOperationException("transitions[charClass]==NOT_COMPUTED||transitions[charClass]==ord");
                            AssignTransition(charClass++, ord);
                        }

                        if (Asserts.Enabled && !(charClass == this.pclass.points.Length || this.pclass.points[charClass] == point))
                            throw new InvalidOperationException("charClass==points.length||points[charClass]==point");
                    }
                    {
                        // process transitions that end on this point
                        // (closes an overlapping interval)
                        int[] transitions = transitionSet.points[i].ends.transitions;
                        int limit = transitionSet.points[i].ends.next;
                        for (int j = 0; j < limit; j += 3)
                        {
                            int dest = transitions[j];
                            statesSet.Decr(dest);
                        }

                        transitionSet.points[i].ends.next = 0;
                        // process transitions that start on this point
                        // (opens a new interval)
                        transitions = transitionSet.points[i].starts.transitions;
                        limit = transitionSet.points[i].starts.next;
                        for (int j = 0; j < limit; j += 3)
                        {
                            int dest = transitions[j];
                            statesSet.Incr(dest);
                        }

                        lastPoint = point;
                        transitionSet.points[i].starts.next = 0;
                    }
                }

                if (Asserts.Enabled && !(statesSet.Size() == 0))
                    throw new InvalidOperationException("statesSet.Count==0");
                if (Asserts.Enabled && !(computedTransitions >= charClass))
                    throw new InvalidOperationException("computedTransitions>=charClass"); // it's also possible that some transitions after the charClass has already
                // been explored
                // no more outgoing transitions, set rest of transition to MISSING
                if (Asserts.Enabled && !(charClass == transitions.Length || transitions[charClass] == MISSING || transitions[charClass] == NOT_COMPUTED))
                    throw new InvalidOperationException("charClass==transitions.length||transitions[charClass]==MISSING||transitions[charClass]==NOT_COMPUTED");
                Arrays.Fill(transitions, charClass, transitions.Length, MISSING);
                computedTransitions = transitions.Length;
            }
        }

        private void InitTransitions()
        {
            if (transitions == null)
            {
                transitions = new int[this.pclass.points.Length];
                Arrays.Fill(transitions, NOT_COMPUTED);
            }
        }

        public override int GetHashCode()
        {
            return hashCode;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            DState dState = (DState)o;
            return hashCode == dState.hashCode && Arrays.Equals(nfaStates, dState.nfaStates);
        }

        public virtual long RamBytesUsed()
        {
            return RamUsageEstimator.AlignObjectSize(sizeof(int) * 3 + 1 + Transition.BYTES_USED * 2 + RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF * 4L) + RamUsageEstimator.SizeOfObject(nfaStates) + RamUsageEstimator.SizeOfObject(transitions);
        }

        private readonly NFARunAutomaton pclass;
    }
}

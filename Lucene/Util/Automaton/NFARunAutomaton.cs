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
    private static readonly int Missing = -1;
    private static readonly int NotComputed = -2;
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(NFARunAutomaton));
    private readonly Automaton automaton;
    private readonly int[] points;
    // Java takes the locks to read as well, twice for each byte of a term, which costs .NET more than the step itself. Here a state, a
    // transition and what is determinized are read without one: they are written once, and whoever finds the number of a state in a
    // transition also finds the state
    //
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
    internal virtual Automaton Automaton => automaton;

    /// <summary>
    /// For a given state and an incoming character (codepoint), return the next state
    /// </summary>
    /// <param name="state">incoming state, should either be 0 or some state that is returned previously by
    ///     this function</param>
    /// <param name="c">codepoint</param>
    /// <returns>the next state or <see cref="Missing"/> if the transition doesn't exist</returns>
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
    /// <param name="state">the state</param>
    /// <returns>whether this state can accept all remaining suffixes.</returns>
    public bool IsMatchAllSuffix(int state)
    {
        return false;
    }

    public virtual int Size
    {
        get
        {
            lock (stateRegistryLock)
            {
                return dStates.Length;
            }
        }
    }

    /// <summary>
    /// Run through a given codepoint array, return accepted or not, should only be used in test
    /// </summary>
    /// <param name="s">String represented by an int array</param>
    /// <returns>accept or not</returns>
    internal virtual bool Run(int[] s)
    {
        int p = 0;
        foreach (int c in s)
        {
            p = Step(p, c);
            if (p == Missing)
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
        DState dState = Volatile.Read(ref dStates)[state];
        if (Asserts.Enabled && !(dState != null))
            throw new InvalidOperationException("dStates[state]!=null");
        return dState;
    }

    /// <summary>
    /// return the ordinal of given DFA state, generate a new ordinal if the given DFA state is a new
    /// one
    /// </summary>
    private int FindDState(DState dState)
    {
        if (dState == null)
        {
            return Missing;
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
                Volatile.Write(ref dStates, ArrayUtil.Grow(dStates, ord + 1));
            }

            Volatile.Write(ref dStates[ord], dState);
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
        t.Source = state;
        t.transitionUpto = -1;
        return dState.outgoingTransitions;
    }

    public virtual void GetNextTransition(Transition t)
    {
        DState dState = GetDState(t.Source);
        dState.Determinize();
        if (Asserts.Enabled && !(t.transitionUpto < points.Length - 1 && t.transitionUpto >= -1))
            throw new InvalidOperationException("t.transitionUpto<points.length-1&&t.transitionUpto>=-1");
        while (dState.transitions[++t.transitionUpto] == Missing)
        {
        }

        if (Asserts.Enabled && !(dState.transitions[t.transitionUpto] != NotComputed))
            throw new InvalidOperationException("dState.transitions[t.transitionUpto]!=NOT_COMPUTED");
        SetTransitionAccordingly(t, dState);
    }

    private void SetTransitionAccordingly(Transition t, DState dState)
    {
        t.Dest = dState.transitions[t.transitionUpto];
        t.Min = points[t.transitionUpto];
        if (t.transitionUpto == points.Length - 1)
        {
            t.Max = alphabetSize - 1;
        }
        else
        {
            t.Max = points[t.transitionUpto + 1] - 1;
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
        dState.Determinize();
        int outgoingTransitions = -1;
        t.transitionUpto = -1;
        t.Source = state;
        while (outgoingTransitions < index && t.transitionUpto < points.Length - 1)
        {
            if (dState.transitions[++t.transitionUpto] != Missing)
            {
                outgoingTransitions++;
            }
        }

        if (Asserts.Enabled && !(outgoingTransitions == index))
            throw new InvalidOperationException("outgoingTransitions==index");
        SetTransitionAccordingly(t, dState);
    }

    public virtual long RamBytesUsed => BaseRamBytes + RamUsageEstimator.SizeOfObject(automaton) + RamUsageEstimator.SizeOfObject(points) + RamUsageEstimator.SizeOfMap(dStateToOrd) + RamUsageEstimator.SizeOfObject(dStates) + RamUsageEstimator.SizeOfObject(classmap);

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
        // after this nothing changes any more
        private bool determinized;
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
            if (Volatile.Read(ref transitions) is { } known && Volatile.Read(ref known[charClass]) is var next && next != NotComputed)
            {
                return next;
            }

            lock (this)
            {
                InitTransitions();
                if (Asserts.Enabled && !(charClass < transitions.Length))
                    throw new InvalidOperationException("charClass<transitions.length");
                if (transitions[charClass] == NotComputed)
                {
                    AssignTransition(charClass, this.pclass.FindDState(Step(this.pclass.points[charClass])));
                    // we could potentially update more than one char classes
                    if (minimalTransition != null)
                    {
                        // to the left
                        int cls = charClass;
                        while (cls > 0 && this.pclass.points[--cls] >= minimalTransition.Min)
                        {
                            if (Asserts.Enabled && !(transitions[cls] == NotComputed || transitions[cls] == transitions[charClass]))
                                throw new InvalidOperationException("transitions[cls]==NOT_COMPUTED||transitions[cls]==transitions[charClass]");
                            AssignTransition(cls, transitions[charClass]);
                        }

                        // to the right
                        cls = charClass;
                        while (cls < this.pclass.points.Length - 1 && this.pclass.points[++cls] <= minimalTransition.Max)
                        {
                            if (Asserts.Enabled && !(transitions[cls] == NotComputed || transitions[cls] == transitions[charClass]))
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
            if (transitions[charClass] == NotComputed)
            {
                computedTransitions++;
                Volatile.Write(ref transitions[charClass], dest);
                if (transitions[charClass] != Missing)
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
                    if (stepTransition.Min <= c && stepTransition.Max >= c)
                    {
                        statesSet.Incr(stepTransition.Dest);
                        left = Math.Max(stepTransition.Min, left);
                        right = Math.Min(stepTransition.Max, right);
                    }

                    if (stepTransition.Max < c)
                    {
                        left = Math.Max(stepTransition.Max + 1, left);
                    }

                    if (stepTransition.Min > c)
                    {
                        right = Math.Min(stepTransition.Min - 1, right);
                        // transitions in automaton are sorted
                        break;
                    }
                }
            }

            if (statesSet.Count == 0)
            {
                return null;
            }

            minimalTransition = new Transition();
            minimalTransition.Min = left;
            minimalTransition.Max = right;
            return new DState(statesSet.GetArray(), this.pclass);
        }

        // determinize this state only
        internal void Determinize()
        {
            if (Volatile.Read(ref determinized))
            {
                return;
            }

            lock (this)
            {
                if (transitions != null && computedTransitions == transitions.Length)
                {
                    // already determinized
                    Volatile.Write(ref determinized, true);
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
                    Arrays.Fill(transitions, Missing);
                    computedTransitions = transitions.Length;
                    Volatile.Write(ref determinized, true);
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
                    if (statesSet.Count > 0)
                    {
                        if (Asserts.Enabled && !(lastPoint != -1))
                            throw new InvalidOperationException("lastPoint!=-1");
                        int ord = this.pclass.FindDState(new DState(statesSet.GetArray(), this.pclass));
                        while (charClass < this.pclass.points.Length && this.pclass.points[charClass] < lastPoint)
                        {
                            AssignTransition(charClass++, Missing);
                        }

                        if (Asserts.Enabled && !(charClass == this.pclass.points.Length || this.pclass.points[charClass] == lastPoint))
                            throw new InvalidOperationException("charClass==points.length||points[charClass]==lastPoint");
                        while (charClass < this.pclass.points.Length && this.pclass.points[charClass] < point)
                        {
                            if (Asserts.Enabled && !(transitions[charClass] == NotComputed || transitions[charClass] == ord))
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

                if (Asserts.Enabled && !(statesSet.Count == 0))
                    throw new InvalidOperationException("statesSet.Count==0");
                if (Asserts.Enabled && !(computedTransitions >= charClass))
                    throw new InvalidOperationException("computedTransitions>=charClass"); // it's also possible that some transitions after the charClass has already
                // been explored
                // no more outgoing transitions, set rest of transition to MISSING
                if (Asserts.Enabled && !(charClass == transitions.Length || transitions[charClass] == Missing || transitions[charClass] == NotComputed))
                    throw new InvalidOperationException("charClass==transitions.length||transitions[charClass]==MISSING||transitions[charClass]==NOT_COMPUTED");
                Arrays.Fill(transitions, charClass, transitions.Length, Missing);
                computedTransitions = transitions.Length;
                Volatile.Write(ref determinized, true);
            }
        }

        private void InitTransitions()
        {
            if (transitions == null)
            {
                int[] none = new int[this.pclass.points.Length];
                Arrays.Fill(none, NotComputed);
                Volatile.Write(ref transitions, none);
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

        public virtual long RamBytesUsed => RamUsageEstimator.AlignObjectSize(sizeof(int) * 3 + 1 + Transition.BytesUsed * 2 + RamUsageEstimator.NumBytesObjectHeader + RamUsageEstimator.NumBytesObjectRef * 4L) + RamUsageEstimator.SizeOfObject(nfaStates) + RamUsageEstimator.SizeOfObject(transitions);

        private readonly NFARunAutomaton pclass;
    }
}

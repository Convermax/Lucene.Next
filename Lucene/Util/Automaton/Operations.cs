using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using Nito.Collections;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util.Automaton;
public sealed class Operations
{
    /// <summary>
    /// Default maximum effort that {@link Operations#determinize} should spend before giving up and
    /// throwing {@link TooComplexToDeterminizeException}.
    /// </summary>
    public static readonly int DEFAULT_DETERMINIZE_WORK_LIMIT = 10000;
    private Operations()
    {
    }

    /// <summary>
    /// Returns an automaton that accepts the concatenation of the languages of the given automata.
    /// 
    /// <p>Complexity: linear in total number of states.
    /// </summary>
    /// <param name = "list">List of automata to be joined</param>
    public static Lucene.Util.Automaton.Automaton Concatenate(IList<Lucene.Util.Automaton.Automaton> list)
    {
        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        // First pass: create all states
        foreach (Lucene.Util.Automaton.Automaton a in list)
        {
            if (a.GetNumStates() == 0)
            {
                // concatenation with empty is empty
                return Automata.MakeEmpty();
            }

            int numStates = a.GetNumStates();
            for (int s = 0; s < numStates; s++)
            {
                result.CreateState();
            }
        }

        // Second pass: add transitions, carefully linking accept
        // states of A to init state of next A:
        int stateOffset = 0;
        Transition t = new Transition();
        for (int i = 0; i < list.Count; i++)
        {
            Lucene.Util.Automaton.Automaton a = list[i];
            int numStates = a.GetNumStates();
            Lucene.Util.Automaton.Automaton nextA = (i == list.Count - 1) ? null : list[i + 1];
            for (int s = 0; s < numStates; s++)
            {
                int numTransitions = a.InitTransition(s, t);
                for (int j = 0; j < numTransitions; j++)
                {
                    a.GetNextTransition(t);
                    result.AddTransition(stateOffset + s, stateOffset + t.dest, t.min, t.max);
                }

                if (a.IsAccept(s))
                {
                    Lucene.Util.Automaton.Automaton followA = nextA;
                    int followOffset = stateOffset;
                    int upto = i + 1;
                    while (true)
                    {
                        if (followA != null)
                        {
                            // Adds a "virtual" epsilon transition:
                            numTransitions = followA.InitTransition(0, t);
                            for (int j = 0; j < numTransitions; j++)
                            {
                                followA.GetNextTransition(t);
                                result.AddTransition(stateOffset + s, followOffset + numStates + t.dest, t.min, t.max);
                            }

                            if (followA.IsAccept(0))
                            {
                                // Keep chaining if followA accepts empty string
                                followOffset += followA.GetNumStates();
                                followA = (upto == list.Count - 1) ? null : list[upto + 1];
                                upto++;
                            }
                            else
                            {
                                break;
                            }
                        }
                        else
                        {
                            result.SetAccept(stateOffset + s, true);
                            break;
                        }
                    }
                }
            }

            stateOffset += numStates;
        }

        if (result.GetNumStates() == 0)
        {
            result.CreateState();
        }

        result.FinishState();
        return Operations.RemoveDeadStates(result);
    }

    /// <summary>
    /// Returns an automaton that accepts the union of the empty string and the language of the given
    /// automaton. This may create a dead state.
    /// 
    /// <p>Complexity: linear in number of states.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Optional(Lucene.Util.Automaton.Automaton a)
    {
        if (a.IsAccept(0))
        {
            // If the initial state is accepted, then the empty string is already accepted.
            return a;
        }

        bool hasTransitionsToInitialState = false;
        Transition t = new Transition();

            for (int state = 0; state < a.GetNumStates(); ++state)
            {
                int count = a.InitTransition(state, t);
                for (int i = 0; i < count; ++i)
                {
                    a.GetNextTransition(t);
                    if (t.dest == 0)
                    {
                        hasTransitionsToInitialState = true;
                        goto outer;
                    }
                }
            }
        outer:


        if (hasTransitionsToInitialState == false)
        {
            // If the automaton has no transition to the initial state, we can simply mark the initial
            // state as accepted.
            Lucene.Util.Automaton.Automaton trresult = new Lucene.Util.Automaton.Automaton();
            trresult.Copy(a);
            if (trresult.GetNumStates() == 0)
            {
                trresult.CreateState();
            }

            trresult.SetAccept(0, true);
            return trresult;
        }

        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        result.CreateState();
        result.SetAccept(0, true);
        if (a.GetNumStates() > 0)
        {
            result.Copy(a);
            result.AddEpsilon(0, 1);
        }

        result.FinishState();
        return result;
    }

    /// <summary>
    /// Returns an automaton that accepts the Kleene star (zero or more concatenated repetitions) of
    /// the language of the given automaton. Never modifies the input automaton language.
    /// 
    /// <p>Complexity: linear in number of states.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Repeat(Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            // Repeating the empty automata will still only accept the empty automata.
            return a;
        }

        if (a.IsAccept(0) && a.GetAcceptStates().Cardinality() == 1)
        {
            // If state 0 is the only accept state, then this automaton already repeats itself.
            return a;
        }

        Automaton.Builder builder = new Automaton.Builder();
        // Create the initial state, which is accepted
        builder.CreateState();
        builder.SetAccept(0, true);
        Transition t = new Transition();
        int[] stateMap = new int[a.GetNumStates()];
        for (int state = 0; state < a.GetNumStates(); ++state)
        {
            if (a.IsAccept(state) == false)
            {
                stateMap[state] = builder.CreateState();
            }
            else if (a.GetNumTransitions(state) == 0)
            {
                // Accept states that have no transitions get merged into state 0.
                stateMap[state] = 0;
            }
            else
            {
                int newState = builder.CreateState();
                stateMap[state] = newState;
                builder.SetAccept(newState, true);
            }
        }

        // Now copy the automaton while renumbering states.
        for (int state = 0; state < a.GetNumStates(); ++state)
        {
            int src = stateMap[state];
            int trcount = a.InitTransition(state, t);
            for (int i = 0; i < trcount; i++)
            {
                a.GetNextTransition(t);
                int dest = stateMap[t.dest];
                builder.AddTransition(src, dest, t.min, t.max);
            }
        }

        // Now copy transitions of the initial state to our new initial state.
        int count = a.InitTransition(0, t);
        for (int i = 0; i < count; i++)
        {
            a.GetNextTransition(t);
            builder.AddTransition(0, stateMap[t.dest], t.min, t.max);
        }

        // Now copy transitions of the initial state to final states to make the automaton repeat
        // itself.
        for (int s = a.GetAcceptStates().NextSetBit(0); s != -1; s = a.GetAcceptStates().NextSetBit(s + 1))
        {
            if (stateMap[s] != 0)
            {
                count = a.InitTransition(0, t);
                for (int i = 0; i < count; i++)
                {
                    a.GetNextTransition(t);
                    builder.AddTransition(stateMap[s], stateMap[t.dest], t.min, t.max);
                }
            }
        }

        return RemoveDeadStates(builder.Finish());
    }

    /// <summary>
    /// Returns an automaton that accepts <code>min</code> or more concatenated repetitions of the
    /// language of the given automaton.
    /// 
    /// <p>Complexity: linear in number of states and in <code>min</code>.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Repeat(Lucene.Util.Automaton.Automaton a, int count)
    {
        if (count == 0)
        {
            return Repeat(a);
        }

        IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
        while (count-- > 0)
        {
            @as.Add(a);
        }

        @as.Add(Repeat(a));
        return Concatenate(@as);
    }

    /// <summary>
    /// Returns an automaton that accepts between <code>min</code> and <code>max</code> (including
    /// both) concatenated repetitions of the language of the given automaton.
    /// 
    /// <p>Complexity: linear in number of states and in <code>min</code> and <code>max</code>.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Repeat(Lucene.Util.Automaton.Automaton a, int min, int max)
    {
        if (min > max)
        {
            return Automata.MakeEmpty();
        }

        Lucene.Util.Automaton.Automaton b;
        if (min == 0)
        {
            b = Automata.MakeEmptyString();
        }
        else if (min == 1)
        {
            b = new Lucene.Util.Automaton.Automaton();
            b.Copy(a);
        }
        else
        {
            IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
            for (int i = 0; i < min; i++)
            {
                @as.Add(a);
            }

            b = Concatenate(@as);
        }

        IntHashSet prevAcceptStates = ToSet(b, 0);
        Automaton.Builder builder = new Automaton.Builder();
        builder.Copy(b);
        for (int i = min; i < max; i++)
        {
            int numStates = builder.GetNumStates();
            builder.Copy(a);
            foreach (IntCursor s in prevAcceptStates)
            {
                builder.AddEpsilon(s.value, numStates);
            }

            prevAcceptStates = ToSet(a, numStates);
        }

        return Operations.RemoveDeadStates(builder.Finish());
    }

    private static IntHashSet ToSet(Lucene.Util.Automaton.Automaton a, int offset)
    {
        int numStates = a.GetNumStates();
        System.BitSet isAccept = a.GetAcceptStates();
        IntHashSet result = new IntHashSet();
        int upto = 0;
        while (upto < numStates && (upto = isAccept.NextSetBit(upto)) != -1)
        {
            result.Add(offset + upto);
            upto++;
        }

        return result;
    }

    /// <summary>
    /// Returns a (deterministic) automaton that accepts the complement of the language of the given
    /// automaton.
    /// 
    /// <p>Complexity: linear in number of states if already deterministic and exponential otherwise.
    /// </summary>
    /// <param name = "determinizeWorkLimit">maximum effort to spend determinizing the automaton. Set higher to
    ///     allow more complex queries and lower to prevent memory exhaustion. {@link
    ///     #DEFAULT_DETERMINIZE_WORK_LIMIT} is a good starting default.</param>
    /// <remarks>
    /// @deprecatedThis operation can be slow and is not recommended for production use. It will be
    ///     removed in Lucene 12.
    /// </remarks>
    [Obsolete("Obsolete")]
    public static Lucene.Util.Automaton.Automaton Complement(Lucene.Util.Automaton.Automaton a, int determinizeWorkLimit)
    {
        a = Totalize(Determinize(a, determinizeWorkLimit));
        int numStates = a.GetNumStates();
        for (int p = 0; p < numStates; p++)
        {
            a.SetAccept(p, !a.IsAccept(p));
        }

        return RemoveDeadStates(a);
    }

    /// <summary>
    /// Returns a (deterministic) automaton that accepts the intersection of the language of <code>a1
    /// </code> and the complement of the language of <code>a2</code>. As a side-effect, the automata
    /// may be determinized, if not already deterministic.
    /// 
    /// <p>Complexity: quadratic in number of states if a2 already deterministic and exponential in
    /// number of a2's states otherwise.
    /// </summary>
    /// <param name = "a1">the initial automaton</param>
    /// <param name = "a2">the automaton to subtract</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend determinizing the automaton. Set higher to
    ///     allow more complex queries and lower to prevent memory exhaustion. {@link
    ///     #DEFAULT_DETERMINIZE_WORK_LIMIT} is a good starting default.</param>
    /// <remarks>
    /// @deprecatedThis operation can be slow and is not recommended for production use. For testing,
    ///     use {@code AutomatonTestUtil.minus()} instead. This method will be removed in Lucene 12.
    /// </remarks>
    [Obsolete("Obsolete")]
    public static Lucene.Util.Automaton.Automaton Minus(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2, int determinizeWorkLimit)
    {
        if (Operations.IsEmpty(a1) || a1 == a2)
        {
            return Automata.MakeEmpty();
        }

        if (Operations.IsEmpty(a2))
        {
            return a1;
        }

        return Intersection(a1, Complement(a2, determinizeWorkLimit));
    }

    /// <summary>
    /// Returns an automaton that accepts the intersection of the languages of the given automata.
    /// Never modifies the input automata languages.
    /// 
    /// <p>Complexity: quadratic in number of states.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Intersection(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2)
    {
        if (a1 == a2)
        {
            return a1;
        }

        if (a1.GetNumStates() == 0)
        {
            return a1;
        }

        if (a2.GetNumStates() == 0)
        {
            return a2;
        }

        Transition[][] transitions1 = a1.GetSortedTransitions();
        Transition[][] transitions2 = a2.GetSortedTransitions();
        Lucene.Util.Automaton.Automaton c = new Lucene.Util.Automaton.Automaton();
        c.CreateState();
        Deque<StatePair> worklist = new Deque<StatePair>();
        Dictionary<StatePair, StatePair> newstates = new Dictionary<StatePair, StatePair>();
        StatePair p = new StatePair(0, 0, 0);
        worklist.Add(p);
        newstates.Put(p, p);
        while (worklist.Count() > 0)
        {
            p = worklist.RemoveFirst();
            c.SetAccept(p.s, a1.IsAccept(p.s1) && a2.IsAccept(p.s2));
            Transition[] t1 = transitions1[p.s1];
            Transition[] t2 = transitions2[p.s2];
            for (int n1 = 0, b2 = 0; n1 < t1.Length; n1++)
            {
                while (b2 < t2.Length && t2[b2].max < t1[n1].min)
                    b2++;
                for (int n2 = b2; n2 < t2.Length && t1[n1].max >= t2[n2].min; n2++)
                    if (t2[n2].max >= t1[n1].min)
                    {
                        StatePair q = new StatePair(t1[n1].dest, t2[n2].dest);
                        StatePair? r = newstates.GetValueOrDefault(q);
                        if (r == null)
                        {
                            q.s = c.CreateState();
                            worklist.Add(q);
                            newstates.Put(q, q);
                            r = q;
                        }

                        int min = t1[n1].min > t2[n2].min ? t1[n1].min : t2[n2].min;
                        int max = t1[n1].max < t2[n2].max ? t1[n1].max : t2[n2].max;
                        c.AddTransition(p.s, r.s, min, max);
                    }
            }
        }

        c.FinishState();
        return RemoveDeadStates(c);
    }

    // TODO: move to test-framework?
    /// <summary>
    /// Returns true if this automaton has any states that cannot be reached from the initial state or
    /// cannot reach an accept state. Cost is O(numTransitions+numStates).
    /// </summary>
    public static bool HasDeadStates(Lucene.Util.Automaton.Automaton a)
    {
        System.BitSet liveStates = GetLiveStates(a);
        int numLive = liveStates.Cardinality();
        int numStates = a.GetNumStates();
        if (Asserts.Enabled && !(numLive <= numStates))
            throw new InvalidOperationException("numLive=" + numLive + " numStates=" + numStates + " " + liveStates);
        return numLive < numStates;
    }

    // TODO: move to test-framework?
    /// <summary>
    /// Returns true if there are dead states reachable from an initial state.
    /// </summary>
    public static bool HasDeadStatesFromInitial(Lucene.Util.Automaton.Automaton a)
    {
        System.BitSet reachableFromInitial = GetLiveStatesFromInitial(a);
        System.BitSet reachableFromAccept = GetLiveStatesToAccept(a);
        reachableFromInitial.AndNot(reachableFromAccept);
        return reachableFromInitial.IsEmpty() == false;
    }

    // TODO: move to test-framework?
    /// <summary>
    /// Returns true if there are dead states that reach an accept state.
    /// </summary>
    public static bool HasDeadStatesToAccept(Lucene.Util.Automaton.Automaton a)
    {
        System.BitSet reachableFromInitial = GetLiveStatesFromInitial(a);
        System.BitSet reachableFromAccept = GetLiveStatesToAccept(a);
        reachableFromAccept.AndNot(reachableFromInitial);
        return reachableFromAccept.IsEmpty() == false;
    }

    /// <summary>
    /// Returns an automaton that accepts the union of the languages of the given automata.
    /// 
    /// <p>Complexity: linear in number of states.
    /// </summary>
    /// <param name = "list">List of automata to be unioned.</param>
    public static Lucene.Util.Automaton.Automaton Union(ICollection<Lucene.Util.Automaton.Automaton> list)
    {
        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        // Create initial state:
        result.CreateState();
        // Copy over all automata
        foreach (Lucene.Util.Automaton.Automaton a in list)
        {
            result.Copy(a);
        }

        // Add epsilon transition from new initial state
        int stateOffset = 1;
        foreach (Lucene.Util.Automaton.Automaton a in list)
        {
            if (a.GetNumStates() == 0)
            {
                continue;
            }

            result.AddEpsilon(0, stateOffset);
            stateOffset += a.GetNumStates();
        }

        result.FinishState();
        return MergeAcceptStatesWithNoTransition(RemoveDeadStates(result));
    }

    // Simple custom ArrayList<Transition>
    internal sealed class TransitionList
    {
        // dest, min, max
        internal int[] transitions = new int[3];
        internal int next;
        public void Add(Transition t)
        {
            if (transitions.Length < next + 3)
            {
                transitions = ArrayUtil.Grow(transitions, next + 3);
            }

            transitions[next] = t.dest;
            transitions[next + 1] = t.min;
            transitions[next + 2] = t.max;
            next += 3;
        }
    }

    // Holds all transitions that start on this int point, or
    // end at this point-1
    internal sealed class PointTransitions : IComparable<PointTransitions>
    {
        internal int point;
        internal readonly TransitionList ends = new TransitionList();
        internal readonly TransitionList starts = new TransitionList();
        public int CompareTo(PointTransitions other)
        {
            return point - other.point;
        }

        public void Reset(int point)
        {
            this.point = point;
            ends.next = 0;
            starts.next = 0;
        }

        public override bool Equals(object other)
        {
            return ((PointTransitions)(other)).point == point;
        }

        public override int GetHashCode()
        {
            return point;
        }
    }

    internal sealed class PointTransitionSet
    {
        internal int count;
        internal PointTransitions[] points = new PointTransitions[5];
        private static readonly int HASHMAP_CUTOVER = 30;
        private readonly IntObjectHashMap<PointTransitions> map = new IntObjectHashMap<PointTransitions>();
        private bool useHash = false;
        private PointTransitions Next(int point)
        {
            // 1st time we are seeing this point
            if (count == points.Length)
            {
                PointTransitions[] newArray = new PointTransitions[ArrayUtil.Oversize(1 + count, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
                Array.Copy(points, 0, newArray, 0, count);
                points = newArray;
            }

            PointTransitions points0 = points[count];
            if (points0 == null)
            {
                points0 = points[count] = new PointTransitions();
            }

            points0.Reset(point);
            count++;
            return points0;
        }

        private PointTransitions Find(int point)
        {
            if (useHash)
            {
                int pi = point;
                PointTransitions p = map[pi];
                if (p == null)
                {
                    p = Next(point);
                    map.Put(pi, p);
                }

                return p;
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    if (points[i].point == point)
                    {
                        return points[i];
                    }
                }

                PointTransitions p = Next(point);
                if (count == HASHMAP_CUTOVER)
                {
                    // switch to HashMap on the fly
                    if (Asserts.Enabled && !(map.Count() == 0))
                        throw new InvalidOperationException("map.Count==0");
                    for (int i = 0; i < count; i++)
                    {
                        map.Put(points[i].point, points[i]);
                    }

                    useHash = true;
                }

                return p;
            }
        }

        public void Reset()
        {
            if (useHash)
            {
                map.Clear();
                useHash = false;
            }

            count = 0;
        }

        public void Sort()
        {
            // Tim sort performs well on already sorted arrays:
            if (count > 1)
                ArrayUtil.TimSort(points, 0, count);
        }

        public void Add(Transition t)
        {
            Find(t.min).starts.Add(t);
            Find(1 + t.max).ends.Add(t);
        }

        public override string ToString()
        {
            StringBuilder s = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    s.Append(' ');
                }

                s.Append(points[i].point).Append(':').Append(points[i].starts.next / 3).Append(',').Append(points[i].ends.next / 3);
            }

            return s.ToString();
        }
    }

    /// <summary>
    /// Determinizes the given automaton.
    /// 
    /// <p>Worst case complexity: exponential in number of states.
    /// </summary>
    /// <param name = "workLimit">Maximum amount of "work" that the powerset construction will spend before
    ///     throwing {@link TooComplexToDeterminizeException}. Higher numbers allow this operation to
    ///     consume more memory and CPU but allow more complex automatons. Use {@link
    ///     #DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't otherwise know what to
    ///     specify.</param>
    /// <exception cref = "TooComplexToDeterminizeException">if determinizing requires more than {@code workLimit}
    ///     "effort"</exception>
    public static Lucene.Util.Automaton.Automaton Determinize(Lucene.Util.Automaton.Automaton a, int workLimit)
    {
        if (a.IsDeterministic())
        {
            // Already determinized
            return a;
        }

        if (a.GetNumStates() <= 1)
        {
            // Already determinized
            return a;
        }

        // subset construction
        Automaton.Builder b = new Automaton.Builder();
        // System.out.println("DET:");
        // a.writeDot("/l/la/lucene/core/detin.dot");
        // Same initial values and state will always have the same hashCode
        FrozenIntSet initialset = new FrozenIntSet(new int[] { 0 }, BitMixer.Mix(0) + 1, 0);
        // Create state 0:
        b.CreateState();
        Deque<FrozenIntSet> worklist = new Deque<FrozenIntSet>();
        Dictionary<IntSet, int> newstate = new Dictionary<IntSet, int>();
        worklist.Add(initialset);
        b.SetAccept(0, a.IsAccept(0));
        newstate.Put(initialset, 0);
        // like Set<Integer,PointTransitions>
        PointTransitionSet points = new PointTransitionSet();
        // like HashMap<Integer,Integer>, maps state to its count
        StateSet statesSet = new StateSet(5);
        Transition t = new Transition();
        long effortSpent = 0;
        // LUCENE-9981: approximate conversion from what used to be a limit on number of states, to
        // maximum "effort":
        long effortLimit = workLimit * (long)(10);
        while (worklist.Count() > 0)
        {
            // TODO (LUCENE-9983): these int sets really do not need to be sorted, and we are paying
            // a high (unnecessary) price for that!  really we just need a low-overhead Map<int,int>
            // that implements equals/hash based only on the keys (ignores the values).  fixing this
            // might be a bigspeedup for determinizing complex automata
            FrozenIntSet s = worklist.RemoveFirst();
            // LUCENE-9981: we more carefully aggregate the net work this automaton is costing us, instead
            // of (overly simplistically) counting number
            // of determinized states:
            effortSpent += s.values.Length;
            if (effortSpent >= effortLimit)
            {
                throw new TooComplexToDeterminizeException(a, workLimit);
            }

            // Collate all outgoing transitions by min/1+max:
            for (int i = 0; i < s.values.Length; i++)
            {
                int s0 = s.values[i];
                int numTransitions = a.GetNumTransitions(s0);
                a.InitTransition(s0, t);
                for (int j = 0; j < numTransitions; j++)
                {
                    a.GetNextTransition(t);
                    points.Add(t);
                }
            }

            if (points.count == 0)
            {
                // No outgoing transitions -- skip it
                continue;
            }

            points.Sort();
            int lastPoint = -1;
            int accCount = 0;
            int r = s.state;
            for (int i = 0; i < points.count; i++)
            {
                int point = points.points[i].point;
                if (statesSet.Size() > 0)
                {
                    if (Asserts.Enabled && !(lastPoint != -1))
                        throw new InvalidOperationException("lastPoint!=-1");
                    bool res = newstate.TryGetValue(statesSet, out int q);
                    if (!res)
                    {
                        q = b.CreateState();
                        FrozenIntSet p = statesSet.Freeze(q);
                        // System.out.println("  make new state=" + q + " -> " + p + " accCount=" + accCount);
                        worklist.Add(p);
                        b.SetAccept(q, accCount > 0);
                        newstate.Put(p, q);
                    }
                    else
                    {
                        if (Asserts.Enabled && !((accCount > 0 ? true : false) == b.IsAccept(q)))
                            throw new InvalidOperationException("accCount=" + accCount + " vs existing accept=" + b.IsAccept(q) + " states=" + statesSet);
                    }

                    b.AddTransition(r, q, lastPoint, point - 1);
                }

                // process transitions that end on this point
                // (closes an overlapping interval)
                int[] transitions = points.points[i].ends.transitions;
                int limit = points.points[i].ends.next;
                for (int j = 0; j < limit; j += 3)
                {
                    int dest = transitions[j];
                    statesSet.Decr(dest);
                    accCount -= a.IsAccept(dest) ? 1 : 0;
                }

                points.points[i].ends.next = 0;
                // process transitions that start on this point
                // (opens a new interval)
                transitions = points.points[i].starts.transitions;
                limit = points.points[i].starts.next;
                for (int j = 0; j < limit; j += 3)
                {
                    int dest = transitions[j];
                    statesSet.Incr(dest);
                    accCount += a.IsAccept(dest) ? 1 : 0;
                }

                lastPoint = point;
                points.points[i].starts.next = 0;
            }

            points.Reset();
            if (Asserts.Enabled && !(statesSet.Size() == 0))
                throw new InvalidOperationException("size=" + statesSet.Size());
        }

        Lucene.Util.Automaton.Automaton result = b.Finish();
        if (Asserts.Enabled && !(result.IsDeterministic()))
            throw new InvalidOperationException("result.IsDeterministic()");
        return result;
    }

    /// <summary>
    /// Returns true if the given automaton accepts no strings.
    /// </summary>
    public static bool IsEmpty(Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            // Common case: no states
            return true;
        }

        if (a.IsAccept(0) == false && a.GetNumTransitions(0) == 0)
        {
            // Common case: just one initial state
            return true;
        }

        if (a.IsAccept(0) == true)
        {
            // Apparently common case: it accepts the damned empty string
            return false;
        }

        Deque<int> workList = new Deque<int>();
        System.BitSet seen = new System.BitSet(a.GetNumStates());
        workList.Add(0);
        seen.Set(0);
        Transition t = new Transition();
        while (workList.IsEmpty() == false)
        {
            int state = workList.RemoveFirst();
            if (a.IsAccept(state))
            {
                return false;
            }

            int count = a.InitTransition(state, t);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                if (seen[t.dest] == false)
                {
                    workList.Add(t.dest);
                    seen.Set(t.dest);
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Returns true if the given automaton accepts all strings.
    /// 
    /// <p>The automaton must be deterministic, or this method may return false.
    /// 
    /// <p>Complexity: linear in number of states and transitions.
    /// </summary>
    public static bool IsTotal(Lucene.Util.Automaton.Automaton a)
    {
        return IsTotal(a, Character.MinCodePoint, Character.MaxCodePoint);
    }

    /// <summary>
    /// Returns true if the given automaton accepts all strings for the specified min/max range of the
    /// alphabet.
    /// 
    /// <p>The automaton must be deterministic, or this method may return false.
    /// 
    /// <p>Complexity: linear in number of states and transitions.
    /// </summary>
    public static bool IsTotal(Lucene.Util.Automaton.Automaton a, int minAlphabet, int maxAlphabet)
    {
        System.BitSet states = GetLiveStates(a);
        Transition spare = new Transition();
        int seenStates = 0;
        for (int state = states.NextSetBit(0); state >= 0; state = states.NextSetBit(state + 1))
        {
            // all reachable states must be accept states
            if (a.IsAccept(state) == false)
                return false;
            // all reachable states must contain transitions covering minAlphabet-maxAlphabet
            int previousLabel = minAlphabet - 1;
            for (int transition = 0; transition < a.GetNumTransitions(state); transition++)
            {
                a.GetTransition(state, transition, spare);
                // no gaps are allowed
                if (spare.min > previousLabel + 1)
                    return false;
                previousLabel = spare.max;
            }

            if (previousLabel < maxAlphabet)
                return false;
            if (state == int.MaxValue)
            {
                // or (state+1) would overflow
                break;
            }

            seenStates++;
        }

        // we've checked all the states, automaton is either total or empty
        return seenStates > 0;
    }

    /// <summary>
    /// Returns true if the given string is accepted by the automaton. The input must be deterministic.
    /// 
    /// <p>Complexity: linear in the length of the string.
    /// 
    /// <p><b>Note:</b> for full performance, use the {@link RunAutomaton} class.
    /// </summary>
    public static bool Run(Lucene.Util.Automaton.Automaton a, string s)
    {
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException("a.IsDeterministic()");
        int state = 0;
        for (int i = 0, cp = 0; i < s.Length; i += Character.CharCount(cp))
        {
            int nextState = a.Step(state, cp = s.CodePointAt(i));
            if (nextState == -1)
            {
                return false;
            }

            state = nextState;
        }

        return a.IsAccept(state);
    }

    /// <summary>
    /// Returns true if the given string (expressed as unicode codepoints) is accepted by the
    /// automaton. The input must be deterministic.
    /// 
    /// <p>Complexity: linear in the length of the string.
    /// 
    /// <p><b>Note:</b> for full performance, use the {@link RunAutomaton} class.
    /// </summary>
    public static bool Run(Lucene.Util.Automaton.Automaton a, IntsRef s)
    {
        if (Asserts.Enabled && !(a.IsDeterministic()))
            throw new InvalidOperationException("a.IsDeterministic()");
        int state = 0;
        for (int i = 0; i < s.length; i++)
        {
            int nextState = a.Step(state, s.ints[s.offset + i]);
            if (nextState == -1)
            {
                return false;
            }

            state = nextState;
        }

        return a.IsAccept(state);
    }

    /// <summary>
    /// Returns the set of live states. A state is "live" if an accept state is reachable from it and
    /// if it is reachable from the initial state.
    /// </summary>
    private static System.BitSet GetLiveStates(Lucene.Util.Automaton.Automaton a)
    {
        System.BitSet live = GetLiveStatesFromInitial(a);
        live.And(GetLiveStatesToAccept(a));
        return live;
    }

    /// <summary>
    /// Returns bitset marking states reachable from the initial state.
    /// </summary>
    private static System.BitSet GetLiveStatesFromInitial(Lucene.Util.Automaton.Automaton a)
    {
        int numStates = a.GetNumStates();
        System.BitSet live = new System.BitSet(numStates);
        if (numStates == 0)
        {
            return live;
        }

        Deque<int> workList = new Deque<int>();
        live.Set(0);
        workList.Add(0);
        Transition t = new Transition();
        while (workList.IsEmpty() == false)
        {
            int s = workList.RemoveFirst();
            int count = a.InitTransition(s, t);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                if (live[t.dest] == false)
                {
                    live.Set(t.dest);
                    workList.Add(t.dest);
                }
            }
        }

        return live;
    }

    /// <summary>
    /// Returns bitset marking states that can reach an accept state.
    /// </summary>
    private static System.BitSet GetLiveStatesToAccept(Lucene.Util.Automaton.Automaton a)
    {
        Automaton.Builder builder = new Automaton.Builder();
        // NOTE: not quite the same thing as what reverse() does:
        Transition t = new Transition();
        int numStates = a.GetNumStates();
        for (int si = 0; si < numStates; si++)
        {
            builder.CreateState();
        }

        for (int sianother = 0; sianother < numStates; sianother++)
        {
            int count = a.InitTransition(sianother, t);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                builder.AddTransition(t.dest, sianother, t.min, t.max);
            }
        }

        Lucene.Util.Automaton.Automaton a2 = builder.Finish();
        Deque<int> workList = new Deque<int>();
        System.BitSet live = new System.BitSet(numStates);
        System.BitSet acceptBits = a.GetAcceptStates();
        int s = 0;
        while (s < numStates && (s = acceptBits.NextSetBit(s)) != -1)
        {
            live.Set(s);
            workList.Add(s);
            s++;
        }

        while (workList.IsEmpty() == false)
        {
            s = workList.RemoveFirst();
            int count = a2.InitTransition(s, t);
            for (int i = 0; i < count; i++)
            {
                a2.GetNextTransition(t);
                if (live[t.dest] == false)
                {
                    live.Set(t.dest);
                    workList.Add(t.dest);
                }
            }
        }

        return live;
    }

    /// <summary>
    /// Removes transitions to dead states (a state is "dead" if it is not reachable from the initial
    /// state or no accept state is reachable from it.)
    /// </summary>
    public static Lucene.Util.Automaton.Automaton RemoveDeadStates(Lucene.Util.Automaton.Automaton a)
    {
        int numStates = a.GetNumStates();
        System.BitSet liveSet = GetLiveStates(a);
        if (liveSet.Cardinality() == numStates)
        {
            return a;
        }

        int[] map = new int[numStates];
        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        // System.out.println("liveSet: " + liveSet + " numStates=" + numStates);
        for (int i = 0; i < numStates; i++)
        {
            if (liveSet[i])
            {
                map[i] = result.CreateState();
                result.SetAccept(map[i], a.IsAccept(i));
            }
        }

        Transition t = new Transition();
        for (int i = 0; i < numStates; i++)
        {
            if (liveSet[i])
            {
                int numTransitions = a.InitTransition(i, t);
                // filter out transitions to dead states:
                for (int j = 0; j < numTransitions; j++)
                {
                    a.GetNextTransition(t);
                    if (liveSet[t.dest])
                    {
                        result.AddTransition(map[i], map[t.dest], t.min, t.max);
                    }
                }
            }
        }

        result.FinishState();
        if (Asserts.Enabled && !(HasDeadStates(result) == false))
            throw new InvalidOperationException("HasDeadStates(result)==false");
        return result;
    }

    /// <summary>
    /// Merge all accept states that don't have outgoing transitions to a single shared state. This is
    /// a subset of minimization that is much cheaper. This helper is useful because operations like
    /// concatenation need to connect accept states of an automaton with the start state of the next
    /// one, so having fewer accept states makes the produced automata simpler.
    /// </summary>
    internal static Lucene.Util.Automaton.Automaton MergeAcceptStatesWithNoTransition(Lucene.Util.Automaton.Automaton a)
    {
        int numStates = a.GetNumStates();
        int numAcceptStatesWithNoTransition = 0;
        int[] acceptStatesWithNoTransition = new int[0];
        System.BitSet acceptStates = a.GetAcceptStates();
        for (int i = 0; i < numStates; ++i)
        {
            if (acceptStates[i] && a.GetNumTransitions(i) == 0)
            {
                acceptStatesWithNoTransition = ArrayUtil.Grow(acceptStatesWithNoTransition, 1 + numAcceptStatesWithNoTransition);
                acceptStatesWithNoTransition[numAcceptStatesWithNoTransition++] = i;
            }
        }

        if (numAcceptStatesWithNoTransition <= 1)
        {
            // No states to merge
            return a;
        }

        // Shrink for simplicity.
        acceptStatesWithNoTransition = ArrayUtil.CopyOfSubArray(acceptStatesWithNoTransition, 0, numAcceptStatesWithNoTransition);
        // Now copy states, preserving accept states.
        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        for (int s = 0; s < numStates; s++)
        {
            int remappedS = Remap(s, acceptStatesWithNoTransition);
            while (result.GetNumStates() <= remappedS)
            {
                result.CreateState();
            }

            if (acceptStates[s])
            {
                result.SetAccept(remappedS, true);
            }
        }

        // Now copy transitions, making sure to remap states.
        Transition t = new Transition();
        for (int s = 0; s < numStates; ++s)
        {
            int remappedSource = Remap(s, acceptStatesWithNoTransition);
            int numTransitions = a.InitTransition(s, t);
            for (int j = 0; j < numTransitions; j++)
            {
                a.GetNextTransition(t);
                int remappedDest = Remap(t.dest, acceptStatesWithNoTransition);
                result.AddTransition(remappedSource, remappedDest, t.min, t.max);
            }
        }

        result.FinishState();
        return result;
    }

    private static int Remap(int s, int[] combinedStates)
    {
        int idx = DummyArrays.BinarySearch(combinedStates, s);
        if (idx >= 0)
        {
            // This state is part of the states that get combined, remap to the first one.
            return combinedStates[0];
        }
        else
        {
            idx = -1 - idx;
            if (idx <= 1)
            {
                // There is either no combined state before the current state, or only the first one, which
                // we're preserving: no renumbering needed.
                return s;
            }
            else
            {
                // Subtract the number of states that get combined into the first combined state.
                return s - (idx - 1);
            }
        }
    }

    /// <summary>
    /// Returns the longest string that is a prefix of all accepted strings and visits each state at
    /// most once. The automaton must not have dead states. If this automaton has already been
    /// converted to UTF-8 (e.g. using {@link UTF32ToUTF8}) then you should use {@link
    /// #getCommonPrefixBytesRef} instead.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton has dead states reachable from the initial
    ///     state.</exception>
    /// <returns>common prefix, which can be an empty (length 0) String (never null)</returns>
    public static string GetCommonPrefix(Lucene.Util.Automaton.Automaton a)
    {
        if (HasDeadStatesFromInitial(a))
        {
            throw new ArgumentException("input automaton has dead states");
        }

        if (IsEmpty(a))
        {
            return "";
        }

        StringBuilder builder = new StringBuilder();
        Transition scratch = new Transition();
        FixedBitSet visited = new FixedBitSet(a.GetNumStates());
        FixedBitSet current = new FixedBitSet(a.GetNumStates());
        FixedBitSet next = new FixedBitSet(a.GetNumStates());
        // start with initial state
        current.Set(0);
            while (true)
            {
                int label = -1;
                // do a pass, stepping all current paths forward once
                for (int state = current.NextSetBit(0); state != DocIdSetIterator.NO_MORE_DOCS; state = state + 1 >= current.Length() ? DocIdSetIterator.NO_MORE_DOCS : current.NextSetBit(state + 1))
                {
                    visited.Set(state);
                    // if it is an accept state, we are done
                    if (a.IsAccept(state))
                    {
                        goto algorithm;
                    }

                    for (int transition = 0; transition < a.GetNumTransitions(state); transition++)
                    {
                        a.GetTransition(state, transition, scratch);
                        if (label == -1)
                        {
                            label = scratch.min;
                        }

                        // either a range of labels, or label that doesn't match all the other paths this round
                        if (scratch.min != scratch.max || scratch.min != label)
                        {
                            goto algorithm;
                        }

                        // mark target state for next iteration
                        next.Set(scratch.dest);
                    }
                }

                if (Asserts.Enabled && !(label != -1))
                    throw new InvalidOperationException("we should not get here since we checked no dead-end states up front!?");
                // add the label to the prefix
                builder.AppendCodePoint(label);
                // swap "current" with "next", clear "next"
                FixedBitSet tmp = current;
                current = next;
                next = tmp;
                next.Clear();
            }
    algorithm:

        return builder.ToString();
    }

    /// <summary>
    /// Returns the longest BytesRef that is a prefix of all accepted strings and visits each state at
    /// most once.
    /// </summary>
    /// <returns>common prefix, which can be an empty (length 0) BytesRef (never null), and might
    ///     possibly include a UTF-8 fragment of a full Unicode character</returns>
    public static BytesRef GetCommonPrefixBytesRef(Lucene.Util.Automaton.Automaton a)
    {
        string prefix = GetCommonPrefix(a);
        BytesRefBuilder builder = new BytesRefBuilder();
        for (int i = 0; i < prefix.Length; i++)
        {
            char ch = prefix.CharAt(i);
            if (ch > 255)
            {
                throw new InvalidOperationException("automaton is not binary");
            }

            builder.Append((byte)(ch));
        }

        return builder.Get();
    }

    /// <summary>
    /// If this automaton accepts a single input, return it. Else, return null. The automaton must be
    /// deterministic.
    /// </summary>
    public static IntsRef GetSingleton(Lucene.Util.Automaton.Automaton a)
    {
        if (a.IsDeterministic() == false)
        {
            throw new ArgumentException("input automaton must be deterministic");
        }

        IntsRefBuilder builder = new IntsRefBuilder();
        IntHashSet visited = new IntHashSet();
        int s = 0;
        Transition t = new Transition();
        while (true)
        {
            visited.Add(s);
            if (a.IsAccept(s) == false)
            {
                if (a.GetNumTransitions(s) == 1)
                {
                    a.GetTransition(s, 0, t);
                    if (t.min == t.max && !visited.Contains(t.dest))
                    {
                        builder.Append(t.min);
                        s = t.dest;
                        continue;
                    }
                }
            }
            else if (a.GetNumTransitions(s) == 0)
            {
                return builder.Get();
            }

            // Automaton accepts more than one string:
            return null;
        }
    }

    /// <summary>
    /// Returns the longest BytesRef that is a suffix of all accepted strings. Worst case complexity:
    /// quadratic with number of states+transitions.
    /// </summary>
    /// <returns>common suffix, which can be an empty (length 0) BytesRef (never null)</returns>
    public static BytesRef GetCommonSuffixBytesRef(Lucene.Util.Automaton.Automaton a)
    {
        // reverse the language of the automaton, then reverse its common prefix.
        Lucene.Util.Automaton.Automaton r = Reverse(a);
        BytesRef @ref = GetCommonPrefixBytesRef(r);
        ReverseBytes(@ref);
        return @ref;
    }

    private static void ReverseBytes(BytesRef @ref)
    {
        if (@ref.length <= 1)
            return;
        int num = @ref.length >> 1;
        for (int i = @ref.offset; i < (@ref.offset + num); i++)
        {
            byte b = @ref.bytes[i];
            @ref.bytes[i] = @ref.bytes[@ref.offset * 2 + @ref.length - i - 1];
            @ref.bytes[@ref.offset * 2 + @ref.length - i - 1] = b;
        }
    }

    /// <summary>
    /// Returns an automaton accepting the reverse language.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton Reverse(Lucene.Util.Automaton.Automaton a)
    {
        if (Operations.IsEmpty(a))
        {
            return new Lucene.Util.Automaton.Automaton();
        }

        int numStates = a.GetNumStates();
        // Build a new automaton with all edges reversed
        Automaton.Builder builder = new Automaton.Builder();
        // Initial node; we'll add epsilon transitions in the end:
        builder.CreateState();
        for (int si = 0; si < numStates; si++)
        {
            builder.CreateState();
        }

        // Old initial state becomes new accept state:
        builder.SetAccept(1, true);
        Transition t = new Transition();
        for (int sianother = 0; sianother < numStates; sianother++)
        {
            int numTransitions = a.GetNumTransitions(sianother);
            a.InitTransition(sianother, t);
            for (int i = 0; i < numTransitions; i++)
            {
                a.GetNextTransition(t);
                builder.AddTransition(t.dest + 1, sianother + 1, t.min, t.max);
            }
        }

        Lucene.Util.Automaton.Automaton result = builder.Finish();
        int s = 0;
        System.BitSet acceptStates = a.GetAcceptStates();
        while (s < numStates && (s = acceptStates.NextSetBit(s)) != -1)
        {
            result.AddEpsilon(0, s + 1);
            s++;
        }

        result.FinishState();
        return RemoveDeadStates(result);
    }

    /// <summary>
    /// Returns a new automaton accepting the same language with added transitions to a dead state so
    /// that from every state and every label there is a transition.
    /// </summary>
    internal static Lucene.Util.Automaton.Automaton Totalize(Lucene.Util.Automaton.Automaton a)
    {
        Lucene.Util.Automaton.Automaton result = new Lucene.Util.Automaton.Automaton();
        int numStates = a.GetNumStates();
        for (int i = 0; i < numStates; i++)
        {
            result.CreateState();
            result.SetAccept(i, a.IsAccept(i));
        }

        int deadState = result.CreateState();
        result.AddTransition(deadState, deadState, Character.MinCodePoint, Character.MaxCodePoint);
        Transition t = new Transition();
        for (int i = 0; i < numStates; i++)
        {
            int maxi = Character.MinCodePoint;
            int count = a.InitTransition(i, t);
            for (int j = 0; j < count; j++)
            {
                a.GetNextTransition(t);
                result.AddTransition(i, t.dest, t.min, t.max);
                if (t.min > maxi)
                {
                    result.AddTransition(i, deadState, maxi, t.min - 1);
                }

                if (t.max + 1 > maxi)
                {
                    maxi = t.max + 1;
                }
            }

            if (maxi <= Character.MaxCodePoint)
            {
                result.AddTransition(i, deadState, maxi, Character.MaxCodePoint);
            }
        }

        result.FinishState();
        return result;
    }

    /// <summary>
    /// Returns the topological sort of all states reachable from the initial state. This method
    /// assumes that the automaton does not contain cycles, and will throw an IllegalArgumentException
    /// if a cycle is detected. The CPU cost is O(numTransitions), and the implementation is
    /// non-recursive, so it will not exhaust the java stack for automaton matching long strings. If
    /// there are dead states in the automaton, they will be removed from the returned array.
    /// 
    /// <p>Note: This method uses a deque to iterative the states, which could potentially consume a
    /// lot of heap space for some automatons. Specifically, automatons with a deep level of states
    /// (i.e., a large number of transitions from the initial state to the final state) may
    /// particularly contribute to high memory usage. The memory consumption of this method can be
    /// considered as O(N), where N is the depth of the automaton (the maximum number of transitions
    /// from the initial state to any state). However, as this method detects cycles, it will never
    /// attempt to use infinite RAM.
    /// </summary>
    /// <param name = "a">the Automaton to be sorted</param>
    /// <returns>the topologically sorted array of state ids</returns>
    public static int[] TopoSortStates(Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            return new int[0];
        }

        int numStates = a.GetNumStates();
        int[] states = new int[numStates];
        int upto = TopoSortStates(a, states);
        if (upto < states.Length)
        {
            // There were dead states
            states = ArrayUtil.CopyOfSubArray(states, 0, upto);
        }

        // Reverse the order:
        for (int i = 0; i < states.Length / 2; i++)
        {
            int s = states[i];
            states[i] = states[states.Length - 1 - i];
            states[states.Length - 1 - i] = s;
        }

        return states;
    }

    /// <summary>
    /// Performs a topological sort on the states of the given Automaton.
    /// </summary>
    /// <param name = "a">The automaton whose states are to be topologically sorted.</param>
    /// <param name = "states">An int array which stores the states.</param>
    /// <returns>the number of states in the final sorted list.</returns>
    /// <exception cref = "IllegalArgumentException">if the input automaton has a cycle.</exception>
    private static int TopoSortStates(Lucene.Util.Automaton.Automaton a, int[] states)
    {
        System.BitSet onStack = new System.BitSet(a.GetNumStates());
        System.BitSet visited = new System.BitSet(a.GetNumStates());
        var stack = new Deque<int>();
        // Assuming that the initial state is 0.
        stack.Push(0);
        int upto = 0;
        Transition t = new Transition();
        while (!stack.IsEmpty())
        {
            // Just peek, don't remove the state yet
            int state = stack.Peek();
            int count = a.InitTransition(state, t);
            bool pushed = false;
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                if (!visited[t.dest])
                {
                    visited.Set(t.dest);
                    // Push the next unvisited state onto the stack
                    stack.Push(t.dest);
                    onStack.Set(state);
                    pushed = true;
                    // Exit the loop, we'll continue from here in the next iteration
                    break;
                }
                else if (onStack[t.dest])
                {
                    // If the state is on the current recursion stack, we have detected a cycle
                    throw new ArgumentException("Input automaton has a cycle.");
                }
            }

            // If we haven't pushed any new state onto the stack, we're done with this state
            if (!pushed)
            {
                // remove the node from the current recursion stack
                onStack.Clear(state);
                stack.Pop();
                states[upto] = state;
                upto++;
            }
        }

        return upto;
    }
}

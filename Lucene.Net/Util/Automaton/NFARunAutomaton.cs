using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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

namespace Org.Apache.Lucene.Util.Automaton;
public class NFARunAutomaton : ByteRunnable, TransitionAccessor, Accountable
{
    /// <summary>
    /// state ordinal of "no such state"
    /// </summary>
    private static readonly int MISSING = -1;
    private static readonly int NOT_COMPUTED = -2;
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(NFARunAutomaton));
    private readonly Org.Apache.Lucene.Util.Automaton.Automaton automaton;
    private readonly int[] points;
    // could init lazily?
    private readonly Dictionary<DState, int> dStateToOrd = new Dictionary();
    private DState[] dStates;
    private readonly int alphabetSize;
    // map from char number to class
    internal readonly int[] classmap;
    private readonly Operations.PointTransitionSet transitionSet = new Operations.PointTransitionSet(); // reusable
    // reusable
    private readonly StateSet statesSet = new StateSet(5);
    /// <summary>
    /// Constructor, assuming alphabet size is the whole Unicode code point space
    /// </summary>
    /// <param name = "automaton">incoming automaton, should be NFA, for DFA please use {@link RunAutomaton} for
    ///     better efficiency</param>
    public NFARunAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton automaton) : this(automaton, Character.MAX_CODE_POINT + 1)
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name = "automaton">incoming automaton, should be NFA, for DFA please use {@link RunAutomaton} *
    ///     for better efficiency</param>
    /// <param name = "alphabetSize">alphabet size</param>
    public NFARunAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton automaton, int alphabetSize)
    {
        this.automaton = automaton;
        points = automaton.GetStartPoints();
        this.alphabetSize = alphabetSize;
        dStates = new DState[10];
        FindDState(new DState(new int[] { 0 }));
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
    /// For a given state and an incoming character (codepoint), return the next state
    /// </summary>
    /// <param name = "state">incoming state, should either be 0 or some state that is returned previously by
    ///     this function</param>
    /// <param name = "c">codepoint</param>
    /// <returns>the next state or {@link #MISSING} if the transition doesn't exist</returns>
    public virtual int Step(int state, int c)
    {
        if (!(dStates[state] != null))
            Debug.Fail("dStates[state]!=null");
        return Step(dStates[state], c);
    }

    public virtual bool IsAccept(int state)
    {
        if (!(dStates[state] != null))
            Debug.Fail("dStates[state]!=null");
        return dStates[state].isAccept;
    }

    public virtual int GetSize()
    {
        return dStates.Length;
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

        return dStates[p].isAccept;
    }

    /// <summary>
    /// From an existing DFA state, step to next DFA state given character c if the transition is
    /// previously tried then this operation will just use the cached result, otherwise it will call
    /// {@link DState#step(int)} to get the next state and cache the result
    /// </summary>
    private int Step(DState dState, int c)
    {
        int charClass = GetCharClass(c);
        return dState.NextState(charClass);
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

        int ord = dStateToOrd.GetOrDefault(dState, -1);
        if (ord >= 0)
        {
            return ord;
        }

        ord = dStateToOrd.Count;
        dStateToOrd.Put(dState, ord);
        if (!(ord >= dStates.Length || dStates[ord] == null))
            Debug.Fail("ord>=dStates.length||dStates[ord]==null");
        if (ord >= dStates.Length)
        {
            dStates = ArrayUtil.Grow(dStates, ord + 1);
        }

        dStates[ord] = dState;
        return ord;
    }

    /// <summary>
    /// Gets character class of given codepoint
    /// </summary>
    internal int GetCharClass(int c)
    {
        if (!(c < alphabetSize))
            Debug.Fail("c<alphabetSize");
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
        t.source = state;
        t.transitionUpto = -1;
        return GetNumTransitions(state);
    }

    public virtual void GetNextTransition(Transition t)
    {
        if (!(t.transitionUpto < points.Length - 1 && t.transitionUpto >= -1))
            Debug.Fail("t.transitionUpto<points.length-1&&t.transitionUpto>=-1");
        while (dStates[t.source].transitions[++t.transitionUpto] == MISSING)
        {
        }

        if (!(dStates[t.source].transitions[t.transitionUpto] != NOT_COMPUTED))
            Debug.Fail("dStates[t.source].transitions[t.transitionUpto]!=NOT_COMPUTED");
        SetTransitionAccordingly(t);
    }

    private void SetTransitionAccordingly(Transition t)
    {
        t.dest = dStates[t.source].transitions[t.transitionUpto];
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
        dStates[state].Determinize();
        return dStates[state].outgoingTransitions;
    }

    public virtual void GetTransition(int state, int index, Transition t)
    {
        dStates[state].Determinize();
        int outgoingTransitions = -1;
        t.transitionUpto = -1;
        t.source = state;
        while (outgoingTransitions < index && t.transitionUpto < points.Length - 1)
        {
            if (dStates[t.source].transitions[++t.transitionUpto] != MISSING)
            {
                outgoingTransitions++;
            }
        }

        if (!(outgoingTransitions == index))
            Debug.Fail("outgoingTransitions==index");
        SetTransitionAccordingly(t);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(automaton) + RamUsageEstimator.SizeOfObject(points) + RamUsageEstimator.SizeOfMap(dStateToOrd) + RamUsageEstimator.SizeOfObject(dStates) + RamUsageEstimator.SizeOfObject(classmap);
    }

    private class DState : Accountable
    {
        private readonly int[] nfaStates;
        // this field is lazily init'd when first time caller wants to add a new transition
        private int[] transitions;
        private readonly int hashCode;
        private readonly bool isAccept;
        private readonly Transition stepTransition = new Transition();
        private Transition minimalTransition;
        private int computedTransitions;
        private int outgoingTransitions;
        private DState(int[] nfaStates)
        {
            if (!(nfaStates != null && nfaStates.Length > 0))
                Debug.Fail("nfaStates!=null&&nfaStates.length>0");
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

        private int NextState(int charClass)
        {
            InitTransitions();
            if (!(charClass < transitions.Length))
                Debug.Fail("charClass<transitions.length");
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
                        if (!(transitions[cls] == NOT_COMPUTED || transitions[cls] == transitions[charClass]))
                            Debug.Fail("transitions[cls]==NOT_COMPUTED||transitions[cls]==transitions[charClass]");
                        AssignTransition(cls, transitions[charClass]);
                    }

                    // to the right
                    cls = charClass;
                    while (cls < this.pclass.points.length - 1 && this.pclass.points[++cls] <= minimalTransition.max)
                    {
                        if (!(transitions[cls] == NOT_COMPUTED || transitions[cls] == transitions[charClass]))
                            Debug.Fail("transitions[cls]==NOT_COMPUTED||transitions[cls]==transitions[charClass]");
                        AssignTransition(cls, transitions[charClass]);
                    }

                    minimalTransition = null;
                }
            }

            return transitions[charClass];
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
            this.pclass.// TODO: fork IntHashSet from hppc instead?
            statesSet.Reset();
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
                        this.pclass.statesSet.Incr(stepTransition.dest);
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

            if (this.pclass.statesSet.Count() == 0)
            {
                return null;
            }

            minimalTransition = new Transition();
            minimalTransition.min = left;
            minimalTransition.max = right;
            return new DState(this.pclass.statesSet.GetArray());
        }

        // determinize this state only
        private void Determinize()
        {
            if (transitions != null && computedTransitions == transitions.Length)
            {
                // already determinized
                return;
            }

            InitTransitions();
            this.pclass.// Mostly forked from Operations.determinize
            transitionSet.Reset();
            foreach (int nfaState in nfaStates)
            {
                int numTransitions = this.pclass.automaton.InitTransition(nfaState, stepTransition);
                for (int i = 0; i < numTransitions; i++)
                {
                    this.pclass.automaton.GetNextTransition(stepTransition);
                    this.pclass.transitionSet.Add(stepTransition);
                }
            }

            if (this.pclass.transitionSet.count == 0)
            {
                // no outgoing transitions
                DummyArrays.Fill(transitions, MISSING);
                computedTransitions = transitions.Length;
                return;
            }

            this.pclass.transitionSet.Sort(); // TODO: could use a PQ (heap) instead, since transitions for each state are
            this.pclass.// sorted
            statesSet.Reset();
            int lastPoint = -1;
            int charClass = 0;
            for (int i = 0; i < this.pclass.transitionSet.count; i++)
            {
                int point = this.pclass.transitionSet.points[i].point;
                if (this.pclass.statesSet.Count() > 0)
                {
                    if (!(lastPoint != -1))
                        Debug.Fail("lastPoint!=-1");
                    int ord = this.pclass.FindDState(new DState(this.pclass.statesSet.GetArray()));
                    while (this.pclass.points[charClass] < lastPoint)
                    {
                        AssignTransition(charClass++, MISSING);
                    }

                    if (!(this.pclass.points[charClass] == lastPoint))
                        Debug.Fail("points[charClass]==lastPoint");
                    while (charClass < this.pclass.points.length && this.pclass.points[charClass] < point)
                    {
                        if (!(transitions[charClass] == NOT_COMPUTED || transitions[charClass] == ord))
                            Debug.Fail("transitions[charClass]==NOT_COMPUTED||transitions[charClass]==ord");
                        AssignTransition(charClass++, ord);
                    }

                    if (!((charClass == this.pclass.points.length && point == this.pclass.alphabetSize) || this.pclass.points[charClass] == point))
                        Debug.Fail("(charClass==points.length&&point==alphabetSize)||points[charClass]==point");
                }

                // process transitions that end on this point
                // (closes an overlapping interval)
                int[] transitions = this.pclass.transitionSet.points[i].ends.transitions;
                int limit = this.pclass.transitionSet.points[i].ends.next;
                for (int j = 0; j < limit; j += 3)
                {
                    int dest = transitions[j];
                    this.pclass.statesSet.Decr(dest);
                }

                this.pclass.transitionSet.points[i].ends.next = 0;
                // process transitions that start on this point
                // (opens a new interval)
                transitions = this.pclass.transitionSet.points[i].starts.transitions;
                limit = this.pclass.transitionSet.points[i].starts.next;
                for (int j = 0; j < limit; j += 3)
                {
                    int dest = transitions[j];
                    this.pclass.statesSet.Incr(dest);
                }

                lastPoint = point;
                this.pclass.transitionSet.points[i].starts.next = 0;
            }

            if (!(this.pclass.statesSet.Count() == 0))
                Debug.Fail("statesSet.Count==0");
            if (!(computedTransitions >= charClass))
                Debug.Fail("computedTransitions>=charClass"); // it's also possible that some transitions after the charClass has already
            // been explored
            // no more outgoing transitions, set rest of transition to MISSING
            if (!(charClass == transitions.Length || transitions[charClass] == MISSING || transitions[charClass] == NOT_COMPUTED))
                Debug.Fail("charClass==transitions.length||transitions[charClass]==MISSING||transitions[charClass]==NOT_COMPUTED");
            DummyArrays.Fill(transitions, charClass, transitions.Length, MISSING);
            computedTransitions = transitions.Length;
        }

        private void InitTransitions()
        {
            if (transitions == null)
            {
                transitions = new int[this.pclass.points.length];
                DummyArrays.Fill(transitions, NOT_COMPUTED);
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
            DState dState = (DState)(o);
            return hashCode == dState.hashCode && DummyArrays.Equals(nfaStates, dState.nfaStates);
        }

        public virtual long RamBytesUsed()
        {
            return RamUsageEstimator.AlignObjectSize(sizeof(int) * 3 + 1 + Transition.BYTES_USED * 2 + RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF * 4L) + RamUsageEstimator.SizeOfObject(nfaStates) + RamUsageEstimator.SizeOfObject(transitions);
        }

        private readonly NFARunAutomaton pclass;
    }
}

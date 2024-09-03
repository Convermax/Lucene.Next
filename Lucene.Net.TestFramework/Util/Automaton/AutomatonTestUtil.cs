using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Util.Automaton;
public class AutomatonTestUtil
{
    /// <summary>
    /// Default maximum number of states that {@link Operations#determinize} should create.
    /// </summary>
    public static readonly int DEFAULT_MAX_DETERMINIZED_STATES = 1000000;
    /// <summary>
    /// Maximum level of recursion allowed in recursive operations.
    /// </summary>
    public static readonly int MAX_RECURSION_LEVEL = 1000;
    /// <summary>
    /// Returns random string, including full unicode range.
    /// </summary>
    public static string RandomRegexp(Random r)
    {
        while (true)
        {
            string regexp = RandomRegexpString(r);
            // we will also generate some undefined unicode queries
            if (!UnicodeUtil.ValidUTF16String(regexp))
                continue;
            try
            {
                new RegExp(regexp, RegExp.NONE);
                return regexp;
            }
            catch (Exception e)
            {
            }
        }
    }

    private static string RandomRegexpString(Random r)
    {
        int end = r.NextInt(20);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        char[] buffer = new char[end];
        for (int i = 0; i < end; i++)
        {
            int t = r.NextInt(15);
            if (0 == t && i < end - 1)
            {
                // High surrogate
                buffer[i++] = (char)(TestUtil.NextInt(r, 0xd800, 0xdbff));
                // Low surrogate
                buffer[i] = (char)(TestUtil.NextInt(r, 0xdc00, 0xdfff));
            }
            else if (t <= 1)
                buffer[i] = (char)(r.NextInt(0x80));
            else if (2 == t)
                buffer[i] = (char)(TestUtil.NextInt(r, 0x80, 0x800));
            else if (3 == t)
                buffer[i] = (char)(TestUtil.NextInt(r, 0x800, 0xd7ff));
            else if (4 == t)
                buffer[i] = (char)(TestUtil.NextInt(r, 0xe000, 0xffff));
            else if (5 == t)
                buffer[i] = '.';
            else if (6 == t)
                buffer[i] = '?';
            else if (7 == t)
                buffer[i] = '*';
            else if (8 == t)
                buffer[i] = '+';
            else if (9 == t)
                buffer[i] = '(';
            else if (10 == t)
                buffer[i] = ')';
            else if (11 == t)
                buffer[i] = '-';
            else if (12 == t)
                buffer[i] = '[';
            else if (13 == t)
                buffer[i] = ']';
            else if (14 == t)
                buffer[i] = '|';
        }

        return new string (buffer, 0, end);
    }

    /// <summary>
    /// picks a random int code point, avoiding surrogates; throws IllegalArgumentException if this
    /// transition only accepts surrogates
    /// </summary>
    private static int GetRandomCodePoint(Random r, int min, int max)
    {
        int code;
        if (max < UnicodeUtil.UNI_SUR_HIGH_START || min > UnicodeUtil.UNI_SUR_HIGH_END)
        {
            // easy: entire range is before or after surrogates
            code = min + r.NextInt(max - min + 1);
        }
        else if (min >= UnicodeUtil.UNI_SUR_HIGH_START)
        {
            if (max > UnicodeUtil.UNI_SUR_LOW_END)
            {
                // after surrogates
                code = 1 + UnicodeUtil.UNI_SUR_LOW_END + r.NextInt(max - UnicodeUtil.UNI_SUR_LOW_END);
            }
            else
            {
                throw new ArgumentException("transition accepts only surrogates: min=" + min + " max=" + max);
            }
        }
        else if (max <= UnicodeUtil.UNI_SUR_LOW_END)
        {
            if (min < UnicodeUtil.UNI_SUR_HIGH_START)
            {
                // before surrogates
                code = min + r.NextInt(UnicodeUtil.UNI_SUR_HIGH_START - min);
            }
            else
            {
                throw new ArgumentException("transition accepts only surrogates: min=" + min + " max=" + max);
            }
        }
        else
        {
            // range includes all surrogates
            int gap1 = UnicodeUtil.UNI_SUR_HIGH_START - min;
            int gap2 = max - UnicodeUtil.UNI_SUR_LOW_END;
            int c = r.NextInt(gap1 + gap2);
            if (c < gap1)
            {
                code = min + c;
            }
            else
            {
                code = UnicodeUtil.UNI_SUR_LOW_END + c - gap1 + 1;
            }
        }

        return code;
    }

    /// <summary>
    /// Lets you retrieve random strings accepted by an Automaton.
    /// 
    /// <p>Once created, call {@link #getRandomAcceptedString(Random)} to get a new string (in UTF-32
    /// codepoints).
    /// </summary>
    public class RandomAcceptedStrings
    {
        private readonly Dictionary<Transition, bool> leadsToAccept;
        private readonly Org.Apache.Lucene.Util.Automaton.Automaton a;
        private readonly Transition[][] transitions;
        private class ArrivingTransition
        {
            internal readonly int from;
            internal readonly Transition t;
            public ArrivingTransition(int from, Transition t)
            {
                this.from = from;
                this.t = t;
            }
        }

        public RandomAcceptedStrings(Org.Apache.Lucene.Util.Automaton.Automaton a)
        {
            this.a = a;
            if (a.GetNumStates() == 0)
            {
                throw new ArgumentException("this automaton accepts nothing");
            }

            this.transitions = a.GetSortedTransitions();
            leadsToAccept = new Dictionary();
            Dictionary<int, IList<ArrivingTransition>> allArriving = new Dictionary();
            LinkedList<int> q = new LinkedList();
            HashSet<int> seen = new HashSet();
            // up all arriving transitions to a given state
            int numStates = a.GetNumStates();
            for (int s = 0; s < numStates; s++)
            {
                foreach (Transition t in transitions[s])
                {
                    IList<ArrivingTransition> tl = allArriving[t.dest];
                    if (tl == null)
                    {
                        tl = new List();
                        allArriving.Put(t.dest, tl);
                    }

                    tl.Add(new ArrivingTransition(s, t));
                }

                if (a.IsAccept(s))
                {
                    q.Add(s);
                    seen.Add(s);
                }
            }

            // backwards:
            while (q.IsEmpty() == false)
            {
                int s = q.RemoveFirst();
                IList<ArrivingTransition> arriving = allArriving[s];
                if (arriving != null)
                {
                    foreach (ArrivingTransition at in arriving)
                    {
                        int from = at.from;
                        if (!seen.Contains(from))
                        {
                            q.Add(from);
                            seen.Add(from);
                            leadsToAccept.Put(at.t, Boolean.TRUE);
                        }
                    }
                }
            }
        }

        public virtual int[] GetRandomAcceptedString(Random r)
        {
            int[] codePoints = new int[0];
            int codepointCount = 0;
            int s = 0;
            while (true)
            {
                if (a.IsAccept(s))
                {
                    if (a.GetNumTransitions(s) == 0)
                    {
                        // stop now
                        break;
                    }
                    else
                    {
                        if (r.NextBoolean())
                        {
                            break;
                        }
                    }
                }

                if (a.GetNumTransitions(s) == 0)
                {
                    throw new Exception("this automaton has dead states");
                }

                bool cheat = r.NextBoolean();
                Transition t;
                if (cheat)
                {
                    // path to an accept state
                    IList<Transition> toAccept = new List();
                    foreach (Transition t0 in transitions[s])
                    {
                        if (leadsToAccept.ContainsKey(t0))
                        {
                            toAccept.Add(t0);
                        }
                    }

                    if (toAccept.Count == 0)
                    {
                        // this is OK -- it means we jumped into a cycle
                        t = transitions[s][r.NextInt(transitions[s].Length)];
                    }
                    else
                    {
                        t = toAccept[r.NextInt(toAccept.Count)];
                    }
                }
                else
                {
                    t = transitions[s][r.NextInt(transitions[s].Length)];
                }

                codePoints = ArrayUtil.Grow(codePoints, codepointCount + 1);
                codePoints[codepointCount++] = GetRandomCodePoint(r, t.min, t.max);
                s = t.dest;
            }

            return ArrayUtil.CopyOfSubArray(codePoints, 0, codepointCount);
        }
    }

    private static Org.Apache.Lucene.Util.Automaton.Automaton RandomSingleAutomaton(Random random)
    {
        while (true)
        {
            try
            {
                Org.Apache.Lucene.Util.Automaton.Automaton a1 = new RegExp(AutomatonTestUtil.RandomRegexp(random), RegExp.NONE).ToAutomaton();
                if (random.NextBoolean())
                {
                    a1 = Operations.Complement(a1, DEFAULT_MAX_DETERMINIZED_STATES);
                }

                return a1;
            }
            catch (TooComplexToDeterminizeException tctde)
            {
            }
        }
    }

    /// <summary>
    /// return a random NFA/DFA for testing
    /// </summary>
    public static Org.Apache.Lucene.Util.Automaton.Automaton RandomAutomaton(Random random)
    {
        // get two random Automata from regexps
        Org.Apache.Lucene.Util.Automaton.Automaton a1 = RandomSingleAutomaton(random);
        Org.Apache.Lucene.Util.Automaton.Automaton a2 = RandomSingleAutomaton(random);
        // combine them in random ways
        switch (random.NextInt(4))
        {
            case 0:
                return Operations.Concatenate(a1, a2);
            case 1:
                return Operations.Union(a1, a2);
            case 2:
                return Operations.Intersection(a1, a2);
            default:
                return Operations.Minus(a1, a2, DEFAULT_MAX_DETERMINIZED_STATES);
                break;
        }
    }

    /// <summary>
    /// Simple, original brics implementation of Brzozowski minimize()
    /// </summary>
    public static Org.Apache.Lucene.Util.Automaton.Automaton MinimizeSimple(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        HashSet<int> initialSet = new HashSet<int>();
        a = DeterminizeSimple(Operations.Reverse(a, initialSet), initialSet);
        initialSet.Clear();
        a = DeterminizeSimple(Operations.Reverse(a, initialSet), initialSet);
        return a;
    }

    /// <summary>
    /// Simple, original brics implementation of determinize()
    /// </summary>
    public static Org.Apache.Lucene.Util.Automaton.Automaton DeterminizeSimple(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        HashSet<int> initialset = new HashSet();
        initialset.Add(0);
        return DeterminizeSimple(a, initialset);
    }

    /// <summary>
    /// Simple, original brics implementation of determinize() Determinizes the given automaton using
    /// the given set of initial states.
    /// </summary>
    public static Org.Apache.Lucene.Util.Automaton.Automaton DeterminizeSimple(Org.Apache.Lucene.Util.Automaton.Automaton a, HashSet<int> initialset)
    {
        if (a.GetNumStates() == 0)
        {
            return a;
        }

        int[] points = a.GetStartPoints();
        // subset construction
        Dictionary<HashSet<int>, HashSet<int>> sets = new Dictionary();
        LinkedList<HashSet<int>> worklist = new LinkedList();
        Dictionary<HashSet<int>, int> newstate = new Dictionary();
        sets.Put(initialset, initialset);
        worklist.Add(initialset);
        Automaton.Builder result = new Automaton.Builder();
        result.CreateState();
        newstate.Put(initialset, 0);
        Transition t = new Transition();
        while (worklist.Count > 0)
        {
            HashSet<int> s = worklist.RemoveFirst();
            int r = newstate[s];
            foreach (int q in s)
            {
                if (a.IsAccept(q))
                {
                    result.SetAccept(r, true);
                    break;
                }
            }

            for (int n = 0; n < points.Length; n++)
            {
                HashSet<int> p = new HashSet();
                foreach (int q in s)
                {
                    int count = a.InitTransition(q, t);
                    for (int i = 0; i < count; i++)
                    {
                        a.GetNextTransition(t);
                        if (t.min <= points[n] && points[n] <= t.max)
                        {
                            p.Add(t.dest);
                        }
                    }
                }

                if (!sets.ContainsKey(p))
                {
                    sets.Put(p, p);
                    worklist.Add(p);
                    newstate.Put(p, result.CreateState());
                }

                int q = newstate[p];
                int min = points[n];
                int max;
                if (n + 1 < points.Length)
                {
                    max = points[n + 1] - 1;
                }
                else
                {
                    max = Character.MAX_CODE_POINT;
                }

                result.AddTransition(r, q, min, max);
            }
        }

        return Operations.RemoveDeadStates(result.Finish());
    }

    /// <summary>
    /// Simple, original implementation of getFiniteStrings.
    /// 
    /// <p>Returns the set of accepted strings, assuming that at most <code>limit</code> strings are
    /// accepted. If more than <code>limit</code> strings are accepted, the first limit strings found
    /// are returned. If <code>limit</code>&lt;0, then the limit is infinite.
    /// 
    /// <p>This implementation is recursive: it uses one stack frame for each digit in the returned
    /// strings (ie, max is the max length returned string).
    /// </summary>
    public static HashSet<IntsRef> GetFiniteStringsRecursive(Org.Apache.Lucene.Util.Automaton.Automaton a, int limit)
    {
        HashSet<IntsRef> strings = new HashSet();
        if (!GetFiniteStrings(a, 0, new HashSet<int>(), strings, new IntsRefBuilder(), limit))
        {
            return strings;
        }

        return strings;
    }

    /// <summary>
    /// Returns the strings that can be produced from the given state, or false if more than <code>
    /// limit</code> strings are found. <code>limit</code>&lt;0 means "infinite".
    /// </summary>
    private static bool GetFiniteStrings(Org.Apache.Lucene.Util.Automaton.Automaton a, int s, HashSet<int> pathstates, HashSet<IntsRef> strings, IntsRefBuilder path, int limit)
    {
        pathstates.Add(s);
        Transition t = new Transition();
        int count = a.InitTransition(s, t);
        for (int i = 0; i < count; i++)
        {
            a.GetNextTransition(t);
            if (pathstates.Contains(t.dest))
            {
                return false;
            }

            for (int n = t.min; n <= t.max; n++)
            {
                path.Append(n);
                if (a.IsAccept(t.dest))
                {
                    strings.Add(path.ToIntsRef());
                    if (limit >= 0 && strings.Count > limit)
                    {
                        return false;
                    }
                }

                if (!GetFiniteStrings(a, t.dest, pathstates, strings, path, limit))
                {
                    return false;
                }

                path.SetLength(path.Length() - 1);
            }
        }

        pathstates.Remove(s);
        return true;
    }

    /// <summary>
    /// Returns true if the language of this automaton is finite. The automaton must not have any dead
    /// states.
    /// </summary>
    public static bool IsFinite(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            return true;
        }

        return IsFinite(new Transition(), a, 0, new Org.Apache.Lucene.Util.BitSet(a.GetNumStates()), new Org.Apache.Lucene.Util.BitSet(a.GetNumStates()), 0);
    }

    // large automata could exceed java's stack so the maximum level of recursion is bounded to 1000
    private static bool IsFinite(Transition scratch, Org.Apache.Lucene.Util.Automaton.Automaton a, int state, Org.Apache.Lucene.Util.BitSet path, Org.Apache.Lucene.Util.BitSet visited, int level)
    {
        if (level > MAX_RECURSION_LEVEL)
        {
            throw new ArgumentException("input automaton is too large: " + level);
        }

        path.Set(state);
        int numTransitions = a.InitTransition(state, scratch);
        for (int t = 0; t < numTransitions; t++)
        {
            a.GetTransition(state, t, scratch);
            if (path[scratch.dest] || (!visited[scratch.dest] && !IsFinite(scratch, a, scratch.dest, path, visited, level + 1)))
            {
                return false;
            }
        }

        path.Clear(state);
        visited.Set(state);
        return true;
    }

    /// <summary>
    /// Checks that an automaton has no detached states that are unreachable from the initial state.
    /// </summary>
    public static void AssertNoDetachedStates(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a2 = Operations.RemoveDeadStates(a);
    }

    /// <summary>
    /// Returns true if the automaton is deterministic.
    /// </summary>
    public static bool IsDeterministicSlow(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        Transition t = new Transition();
        int numStates = a.GetNumStates();
        for (int s = 0; s < numStates; s++)
        {
            int count = a.InitTransition(s, t);
            int lastMax = -1;
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                if (t.min <= lastMax)
                {
                    return false;
                }

                lastMax = t.max;
            }
        }

        return true;
    }
}
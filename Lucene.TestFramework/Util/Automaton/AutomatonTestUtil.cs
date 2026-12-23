using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Tests.Util.Automaton;
public class AutomatonTestUtil : DummyAssert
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
    /// Returns an automaton that accepts the difference of the languages of the given automata.
    /// 
    /// <p>This is a test utility method that wraps {@link Operations#intersection} and {@link
    /// Operations#complement}. It is provided here for testing purposes as the minus operation can be
    /// slow and is not recommended for production use.
    /// </summary>
    /// <param name = "a1">the first automaton</param>
    /// <param name = "a2">the second automaton</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend determinizing the complement</param>
    /// <returns>automaton accepting the difference</returns>
    public static Lucene.Util.Automaton.Automaton Minus(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2, int determinizeWorkLimit)
    {
        if (Operations.IsEmpty(a1) || a1 == a2)
        {
            return Lucene.Util.Automaton.Automata.MakeEmpty();
        }

        if (Operations.IsEmpty(a2))
        {
            return a1;
        }

        return Operations.Intersection(a1, Operations.Complement(a2, determinizeWorkLimit));
    }

    /// <summary>
    /// Returns random string, including full unicode range.
    /// </summary>
    public static string RandomRegexp(Random r)
    {
        while (true)
        {
            string regexp = RandomRegexpString(r);
            // we will also generate some undefined unicode queries
            if (!UnicodeUtil.ValidUTF16String(CharBuffer.Wrap(regexp)))
                continue;
            try
            {
                new RegExp(regexp, RegExp.NONE);
                return regexp;
            }
            catch (Exception _)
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
                // Make a surrogate pair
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

        if (Asserts.Enabled && !(code >= min && code <= max && (code < UnicodeUtil.UNI_SUR_HIGH_START || code > UnicodeUtil.UNI_SUR_LOW_END)))
            throw new InvalidOperationException("code=" + code + " min=" + min + " max=" + max);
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
        private readonly Lucene.Util.Automaton.Automaton a;
        private readonly Transition[][] transitions;
        private record ArrivingTransition(int from, Transition t)
        {
        }

        public RandomAcceptedStrings(Lucene.Util.Automaton.Automaton a)
        {
            this.a = a;
            if (a.GetNumStates() == 0)
            {
                throw new ArgumentException("this automaton accepts nothing");
            }

            this.transitions = a.GetSortedTransitions();
            leadsToAccept = new Dictionary<Transition, bool>();
            Dictionary<int, IList<ArrivingTransition>> allArriving = new Dictionary<int, IList<ArrivingTransition>>();
            ArrayDeque<int> q = new ArrayDeque<int>();
            HashSet<int> seen = new HashSet<int>();
            // reverse map the transitions, so we can quickly look
            // up all arriving transitions to a given state
            int numStates = a.GetNumStates();
            for (int s = 0; s < numStates; s++)
            {
                foreach (Transition t in transitions[s])
                {
                    IList<ArrivingTransition>? tl = allArriving.GetValueOrDefault(t.dest);
                    if (tl == null)
                    {
                        tl = new List<ArrivingTransition>();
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

            // Breadth-first search, from accept states,
            // backwards:
            while (q.IsEmpty() == false)
            {
                int s = q.Remove();
                IList<ArrivingTransition>? arriving = allArriving.GetValueOrDefault(s);
                if (arriving != null)
                {
                    foreach (ArrivingTransition at in arriving)
                    {
                        int from = at.from;
                        if (!seen.Contains(from))
                        {
                            q.Add(from);
                            seen.Add(from);
                            leadsToAccept.Put(at.t, true);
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
                    // pick a transition that we know is the fastest
                    // path to an accept state
                    IList<Transition> toAccept = new List<Transition>();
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

    private static Lucene.Util.Automaton.Automaton RandomSingleAutomaton(Random random)
    {
        while (true)
        {
            try
            {
                Lucene.Util.Automaton.Automaton a1 = new RegExp(AutomatonTestUtil.RandomRegexp(random), RegExp.NONE).ToAutomaton();
                if (random.NextBoolean())
                {
                    a1 = Operations.Complement(a1, DEFAULT_MAX_DETERMINIZED_STATES);
                }

                return a1;
            }
            catch (TooComplexToDeterminizeException _)
            {
            }
        }
    }

    /// <summary>
    /// return a random NFA/DFA for testing
    /// </summary>
    public static Lucene.Util.Automaton.Automaton RandomAutomaton(Random random)
    {
        // get two random Automata from regexps
        Lucene.Util.Automaton.Automaton a1 = RandomSingleAutomaton(random);
        Lucene.Util.Automaton.Automaton a2 = RandomSingleAutomaton(random);
        // combine them in random ways
        switch (random.NextInt(4))
        {
            case 0:
                return Operations.Concatenate(new List<Lucene.Util.Automaton.Automaton> { a1, a2 });
            case 1:
                return Operations.Union(new List<Lucene.Util.Automaton.Automaton> { a1, a2 });
            case 2:
                return Operations.Intersection(a1, a2);
            default:
                return Minus(a1, a2, DEFAULT_MAX_DETERMINIZED_STATES);
                break;
        }
    }

    /*
     * below are original, unoptimized implementations of DFA operations for testing. These are from
     * brics automaton, full license (BSD) below:
     */
    /*
   * dk.brics.automaton
   *
   * Copyright (c) 2001-2009 Anders Moeller
   * All rights reserved.
   *
   * Redistribution and use in source and binary forms, with or without
   * modification, are permitted provided that the following conditions
   * are met:
   * 1. Redistributions of source code must retain the above copyright
   *    notice, this list of conditions and the following disclaimer.
   * 2. Redistributions in binary form must reproduce the above copyright
   *    notice, this list of conditions and the following disclaimer in the
   *    documentation and/or other materials provided with the distribution.
   * 3. The name of the author may not be used to endorse or promote products
   *    derived from this software without specific prior written permission.
   *
   * THIS SOFTWARE IS PROVIDED BY THE AUTHOR ``AS IS'' AND ANY EXPRESS OR
   * IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
   * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.
   * IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY DIRECT, INDIRECT,
   * INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
   * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
   * DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
   * THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
   * (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF
   * THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
   */
    /// <summary>
    /// Original brics implementation of reverse(). It tries to satisfy multiple use-cases by
    /// populating a set of initial states too.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton ReverseOriginal(Lucene.Util.Automaton.Automaton a, HashSet<int> initialStates)
    {
        if (Operations.IsEmpty(a))
        {
            return new Lucene.Util.Automaton.Automaton();
        }

        int numStates = a.GetNumStates();
        // Build a new automaton with all edges reversed
        Lucene.Util.Automaton.Automaton.Builder builder = new Lucene.Util.Automaton.Automaton.Builder();
        // Initial node; we'll add epsilon transitions in the end:
        builder.CreateState();
        for (int st = 0; st < numStates; st++)
        {
            builder.CreateState();
        }

        // Old initial state becomes new accept state:
        builder.SetAccept(1, true);
        Transition t = new Transition();
        for (int st = 0; st < numStates; st++)
        {
            int numTransitions = a.GetNumTransitions(st);
            a.InitTransition(st, t);
            for (int i = 0; i < numTransitions; i++)
            {
                a.GetNextTransition(t);
                builder.AddTransition(t.dest + 1, st + 1, t.min, t.max);
            }
        }

        Lucene.Util.Automaton.Automaton result = builder.Finish();
        int s = 0;
        System.BitSet acceptStates = a.GetAcceptStates();
        while (s < numStates && (s = acceptStates.NextSetBit(s)) != -1)
        {
            result.AddEpsilon(0, s + 1);
            if (initialStates != null)
            {
                initialStates.Add(s + 1);
            }

            s++;
        }

        result.FinishState();
        return result;
    }

    /// <summary>
    /// Simple, original brics implementation of Brzozowski minimize()
    /// </summary>
    public static Lucene.Util.Automaton.Automaton MinimizeSimple(Lucene.Util.Automaton.Automaton a)
    {
        HashSet<int> initialSet = new HashSet<int>();
        a = DeterminizeSimple(ReverseOriginal(a, initialSet), initialSet);
        initialSet.Clear();
        a = DeterminizeSimple(ReverseOriginal(a, initialSet), initialSet);
        return a;
    }

    /// <summary>
    /// Asserts that an automaton is a minimal DFA.
    /// </summary>
    public static void AssertMinimalDFA(Lucene.Util.Automaton.Automaton automaton)
    {
        AssertCleanDFA(automaton);
        Lucene.Util.Automaton.Automaton minimized = MinimizeSimple(automaton);
        AssertEquals(minimized.GetNumStates(), automaton.GetNumStates());
    }

    /// <summary>
    /// Asserts that an automaton is a DFA with no dead states
    /// </summary>
    public static void AssertCleanDFA(Lucene.Util.Automaton.Automaton automaton)
    {
        AssertCleanNFA(automaton);
        AssertTrue("must be deterministic", automaton.IsDeterministic());
    }

    /// <summary>
    /// Asserts that an automaton has no dead states
    /// </summary>
    public static void AssertCleanNFA(Lucene.Util.Automaton.Automaton automaton)
    {
        AssertFalse("has dead states reachable from initial", Operations.HasDeadStatesFromInitial(automaton));
        AssertFalse("has dead states leading to accept", Operations.HasDeadStatesToAccept(automaton));
        AssertFalse("has unreachable dead states (ghost states)", Operations.HasDeadStates(automaton));
    }

    /// <summary>
    /// Simple, original brics implementation of determinize()
    /// </summary>
    public static Lucene.Util.Automaton.Automaton DeterminizeSimple(Lucene.Util.Automaton.Automaton a)
    {
        HashSet<int> initialset = new HashSet<int>();
        initialset.Add(0);
        return DeterminizeSimple(a, initialset);
    }

    /// <summary>
    /// Simple, original brics implementation of determinize() Determinizes the given automaton using
    /// the given set of initial states.
    /// </summary>
    public static Lucene.Util.Automaton.Automaton DeterminizeSimple(Lucene.Util.Automaton.Automaton a, HashSet<int> initialset)
    {
        if (a.GetNumStates() == 0)
        {
            return a;
        }

        int[] points = a.GetStartPoints();
        // subset construction
        Dictionary<HashSet<int>, HashSet<int>> sets = new Dictionary<HashSet<int>, HashSet<int>>(new HashSetComparer<int>());
        ArrayDeque<HashSet<int>> worklist = new ArrayDeque<HashSet<int>>();
        Dictionary<HashSet<int>, int> newstate = new Dictionary<HashSet<int>, int>(new HashSetComparer<int>());
        sets.Put(initialset, initialset);
        worklist.Add(initialset);
        Lucene.Util.Automaton.Automaton.Builder result = new Lucene.Util.Automaton.Automaton.Builder();
        result.CreateState();
        newstate.Put(initialset, 0);
        Transition t = new Transition();
        while (worklist.Count > 0)
        {
            HashSet<int> s = worklist.Remove();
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
                HashSet<int> p = new HashSet<int>();
                foreach (int subq in s)
                {
                    int count = a.InitTransition(subq, t);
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
                    max = Character.MaxCodePoint;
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
    public static HashSet<IntsRef> GetFiniteStringsRecursive(Lucene.Util.Automaton.Automaton a, int limit)
    {
        HashSet<IntsRef> strings = new HashSet<IntsRef>();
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
    private static bool GetFiniteStrings(Lucene.Util.Automaton.Automaton a, int s, HashSet<int> pathstates, HashSet<IntsRef> strings, IntsRefBuilder path, int limit)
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
    public static bool IsFinite(Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            return true;
        }

        return IsFinite(new Transition(), a, 0, new System.BitSet(a.GetNumStates()), new System.BitSet(a.GetNumStates()), 0);
    }

    /// <summary>
    /// Checks whether there is a loop containing state. (This is sufficient since there are never
    /// transitions to dead states.)
    /// </summary>
     // TODO: not great that this is recursive... in theory a
    // large automata could exceed java's stack so the maximum level of recursion is bounded to 1000
    private static bool IsFinite(Transition scratch, Lucene.Util.Automaton.Automaton a, int state, System.BitSet path, System.BitSet visited, int level)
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
    public static void AssertNoDetachedStates(Lucene.Util.Automaton.Automaton a)
    {
        Lucene.Util.Automaton.Automaton a2 = Operations.RemoveDeadStates(a);
        if (Asserts.Enabled && !(a.GetNumStates() == a2.GetNumStates()))
            throw new InvalidOperationException("automaton has " + (a.GetNumStates() - a2.GetNumStates()) + " detached states");
    }

    /// <summary>
    /// Returns true if the automaton is deterministic.
    /// </summary>
    public static bool IsDeterministicSlow(Lucene.Util.Automaton.Automaton a)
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
                    if (Asserts.Enabled && !(a.IsDeterministic() == false))
                        throw new InvalidOperationException("a.IsDeterministic()==false");
                    return false;
                }

                lastMax = t.max;
            }
        }

        if (Asserts.Enabled && !(a.IsDeterministic() == true))
            throw new InvalidOperationException("a.IsDeterministic()==true");
        return true;
    }

    /// <summary>
    /// Returns true if these two automata accept exactly the same language. This is a costly
    /// computation! Both automata must be determinized and have no dead states!
    /// </summary>
    public static bool SameLanguage(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2)
    {
        if (a1 == a2)
        {
            return true;
        }

        return SubsetOf(a2, a1) && SubsetOf(a1, a2);
    }

    /// <summary>
    /// Returns true if the language of <code>a1</code> is a subset of the language of <code>a2</code>.
    /// Both automata must be determinized and must have no dead states.
    /// 
    /// <p>Complexity: quadratic in number of states.
    /// </summary>
    public static bool SubsetOf(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2)
    {
        if (a1.IsDeterministic() == false)
        {
            throw new ArgumentException("a1 must be deterministic");
        }

        if (a2.IsDeterministic() == false)
        {
            throw new ArgumentException("a2 must be deterministic");
        }

        if (Asserts.Enabled && !(Operations.HasDeadStatesFromInitial(a1) == false))
            throw new InvalidOperationException("Operations.HasDeadStatesFromInitial(a1)==false");
        if (Asserts.Enabled && !(Operations.HasDeadStatesFromInitial(a2) == false))
            throw new InvalidOperationException("Operations.HasDeadStatesFromInitial(a2)==false");
        if (a1.GetNumStates() == 0)
        {
            // Empty language is always a subset of any other language
            return true;
        }
        else if (a2.GetNumStates() == 0)
        {
            return Operations.IsEmpty(a1);
        }

        // TODO: cutover to iterators instead
        Transition[][] transitions1 = a1.GetSortedTransitions();
        Transition[][] transitions2 = a2.GetSortedTransitions();
        Deque<StatePair> worklist = new Deque<StatePair>();
        HashSet<StatePair> visited = new HashSet<StatePair>();
        StatePair p = new StatePair(0, 0);
        worklist.Add(p);
        visited.Add(p);
        while (worklist.Count() > 0)
        {
            p = worklist.RemoveFirst();
            if (a1.IsAccept(p.s1) && a2.IsAccept(p.s2) == false)
            {
                return false;
            }

            Transition[] t1 = transitions1[p.s1];
            Transition[] t2 = transitions2[p.s2];
            for (int n1 = 0, b2 = 0; n1 < t1.Length; n1++)
            {
                while (b2 < t2.Length && t2[b2].max < t1[n1].min)
                {
                    b2++;
                }

                int min1 = t1[n1].min, max1 = t1[n1].max;
                for (int n2 = b2; n2 < t2.Length && t1[n1].max >= t2[n2].min; n2++)
                {
                    if (t2[n2].min > min1)
                    {
                        return false;
                    }

                    if (t2[n2].max < Character.MaxCodePoint)
                    {
                        min1 = t2[n2].max + 1;
                    }
                    else
                    {
                        min1 = Character.MaxCodePoint;
                        max1 = Character.MinCodePoint;
                    }

                    StatePair q = new StatePair(t1[n1].dest, t2[n2].dest);
                    if (!visited.Contains(q))
                    {
                        worklist.Add(q);
                        visited.Add(q);
                    }
                }

                if (min1 <= max1)
                {
                    return false;
                }
            }
        }

        return true;
    }
}

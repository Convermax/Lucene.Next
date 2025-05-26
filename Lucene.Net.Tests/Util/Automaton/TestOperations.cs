using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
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
public class TestOperations : LuceneTestCase
{
    /// <summary>
    /// Test string union.
    /// </summary>
    public virtual void TestStringUnion()
    {
        IList<BytesRef> strings = new List();
        for (int i = RandomNumbers.RandomIntBetween(Random(), 0, 1000); --i >= 0;)
        {
            strings.Add(new BytesRef(TestUtil.RandomUnicodeString(Random())));
        }

        Collections.Sort(strings);
        Org.Apache.Lucene.Util.Automaton.Automaton union = Automata.MakeStringUnion(strings);
        AssertTrue(union.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(union));
        Org.Apache.Lucene.Util.Automaton.Automaton naiveUnion = NaiveUnion(strings);
        AssertTrue(naiveUnion.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(naiveUnion));
        AssertTrue(AutomatonTestUtil.SameLanguage(union, naiveUnion));
    }

    private static Org.Apache.Lucene.Util.Automaton.Automaton NaiveUnion(IList<BytesRef> strings)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton[] eachIndividual = new Org.Apache.Lucene.Util.Automaton.Automaton[strings.Count];
        int i = 0;
        foreach (BytesRef bref in strings)
        {
            eachIndividual[i++] = Automata.MakeString(bref.Utf8ToString());
        }

        return Operations.Determinize(Operations.Union(Arrays.AsList(eachIndividual)), DEFAULT_DETERMINIZE_WORK_LIMIT);
    }

    /// <summary>
    /// Test concatenation with empty language returns empty
    /// </summary>
    public virtual void TestEmptyLanguageConcatenate()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString("a");
        Org.Apache.Lucene.Util.Automaton.Automaton concat = Operations.Concatenate(a, Automata.MakeEmpty());
        AssertTrue(Operations.IsEmpty(concat));
    }

    /// <summary>
    /// Test case for the topoSortStates method when the input Automaton contains a cycle. This test
    /// case constructs an Automaton with two disjoint sets of states—one without a cycle and one with
    /// a cycle. The topoSortStates method should detect the presence of a cycle and throw an
    /// IllegalArgumentException.
    /// </summary>
    public virtual void TestCycledAutomaton()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = GenerateRandomAutomaton(true);
        ArgumentException exc = ExpectThrows(typeof(ArgumentException), (() => TopoSortStates(a)));
        AssertTrue(exc.GetMessage().Contains("Input automaton has a cycle"));
    }

    public virtual void TestTopoSortStates()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = GenerateRandomAutomaton(false);
        int[] sorted = TopoSortStates(a);
        int[] stateMap = new int[a.GetNumStates()];
        DummyArrays.Fill(stateMap, -1);
        int order = 0;
        foreach (int state in sorted)
        {
            AssertEquals(-1, stateMap[state]);
            stateMap[state] = (order++);
        }

        Transition transition = new Transition();
        foreach (int state in sorted)
        {
            int count = a.InitTransition(state, transition);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(transition);
                // ensure dest's order is higher than current state
                AssertTrue(stateMap[transition.dest] > stateMap[state]);
            }
        }
    }

    /// <summary>
    /// Test optimization to concatenate() with empty String to an NFA
    /// </summary>
    public virtual void TestEmptySingletonNFAConcatenate()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton singleton = Automata.MakeString("");
        Org.Apache.Lucene.Util.Automaton.Automaton expandedSingleton = singleton;
        // an NFA (two transitions for 't' from initial state)
        Org.Apache.Lucene.Util.Automaton.Automaton nfa = Operations.Union(Automata.MakeString("this"), Automata.MakeString("three"));
        Org.Apache.Lucene.Util.Automaton.Automaton concat1 = Operations.Concatenate(expandedSingleton, nfa);
        Org.Apache.Lucene.Util.Automaton.Automaton concat2 = Operations.Concatenate(singleton, nfa);
        AssertFalse(concat2.IsDeterministic());
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(concat1, 100), Operations.Determinize(concat2, 100)));
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(nfa, 100), Operations.Determinize(concat1, 100)));
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(nfa, 100), Operations.Determinize(concat2, 100)));
    }

    public virtual void TestGetRandomAcceptedString()
    {
        int ITER1 = AtLeast(100);
        int ITER2 = AtLeast(100);
        for (int i = 0; i < ITER1; i++)
        {
            RegExp re = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE);
            // System.out.println("TEST i=" + i + " re=" + re);
            Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Determinize(re.ToAutomaton(), DEFAULT_DETERMINIZE_WORK_LIMIT);
            AssertFalse(Operations.IsEmpty(a));
            AutomatonTestUtil.RandomAcceptedStrings rx = new AutomatonTestUtil.RandomAcceptedStrings(a);
            for (int j = 0; j < ITER2; j++)
            {
                // System.out.println("TEST: j=" + j);
                int[] acc = null;
                try
                {
                    acc = rx.GetRandomAcceptedString(Random());
                    string s = UnicodeUtil.NewString(acc, 0, acc.Length);
                    // a.writeDot("adot");
                    AssertTrue(Operations.Run(a, s));
                }
                catch (Exception t)
                {
                    System.@out.Println("regexp: " + re);
                    if (acc != null)
                    {
                        System.@out.Println("fail acc re=" + re + " count=" + acc.Length);
                        for (int k = 0; k < acc.Length; k++)
                        {
                            System.@out.Println("  " + Integer.ToHexString(acc[k]));
                        }
                    }

                    throw t;
                }
            }
        }
    }

    public virtual void TestIsFiniteEatsStack()
    {
        char[] chars = new char[50000];
        TestUtil.RandomFixedLengthUnicodeString(Random(), chars, 0, chars.Length);
        string bigString1 = new string (chars);
        TestUtil.RandomFixedLengthUnicodeString(Random(), chars, 0, chars.Length);
        string bigString2 = new string (chars);
        Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Union(Automata.MakeString(bigString1), Automata.MakeString(bigString2));
        ArgumentException exc = ExpectThrows(typeof(ArgumentException), (() => AutomatonTestUtil.IsFinite(a)));
        AssertTrue(exc.GetMessage().Contains("input automaton is too large"));
    }

    public virtual void TestIsTotal()
    {
        // minimal
        AssertFalse(Operations.IsTotal(Automata.MakeEmpty()));
        AssertFalse(Operations.IsTotal(Automata.MakeEmptyString()));
        AssertTrue(Operations.IsTotal(Automata.MakeAnyString()));
        AssertTrue(Operations.IsTotal(Automata.MakeAnyBinary(), 0, 255));
        AssertFalse(Operations.IsTotal(Automata.MakeNonEmptyBinary(), 0, 255));
        // deterministic, but not minimal
        AssertTrue(Operations.IsTotal(Operations.Repeat(Automata.MakeAnyChar())));
        Org.Apache.Lucene.Util.Automaton.Automaton tricky = Operations.Repeat(Operations.Union(Automata.MakeCharRange(Character.MIN_CODE_POINT, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT)));
        AssertTrue(Operations.IsTotal(tricky));
        // not total, but close
        Org.Apache.Lucene.Util.Automaton.Automaton tricky2 = Operations.Repeat(Operations.Union(Automata.MakeCharRange(Character.MIN_CODE_POINT + 1, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT)));
        AssertFalse(Operations.IsTotal(tricky2));
        Org.Apache.Lucene.Util.Automaton.Automaton tricky3 = Operations.Repeat(Operations.Union(Automata.MakeCharRange(Character.MIN_CODE_POINT, 99), Automata.MakeCharRange(101, Character.MAX_CODE_POINT)));
        AssertFalse(Operations.IsTotal(tricky3));
        Org.Apache.Lucene.Util.Automaton.Automaton tricky4 = Operations.Repeat(Operations.Union(Automata.MakeCharRange(Character.MIN_CODE_POINT, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT - 1)));
        AssertFalse(Operations.IsTotal(tricky4));
    }

    /// <summary>
    /// Returns the set of all accepted strings.
    /// 
    /// <p>This method exist just to ease testing. For production code directly use {@link
    /// FiniteStringsIterator} instead.
    /// </summary>
    /// <remarks>@seeFiniteStringsIterator</remarks>
    public static HashSet<IntsRef> GetFiniteStrings(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        return GetFiniteStrings(new FiniteStringsIterator(a));
    }

    /// <summary>
    /// Returns the set of accepted strings, up to at most <code>limit</code> strings.
    /// 
    /// <p>This method exist just to ease testing. For production code directly use {@link
    /// LimitedFiniteStringsIterator} instead.
    /// </summary>
    /// <remarks>@seeLimitedFiniteStringsIterator</remarks>
    public static HashSet<IntsRef> GetFiniteStrings(Org.Apache.Lucene.Util.Automaton.Automaton a, int limit)
    {
        return GetFiniteStrings(new LimitedFiniteStringsIterator(a, limit));
    }

    /// <summary>
    /// Get all finite strings of an iterator.
    /// </summary>
    private static HashSet<IntsRef> GetFiniteStrings(FiniteStringsIterator iterator)
    {
        HashSet<IntsRef> result = new HashSet();
        for (IntsRef finiteString; (finiteString = iterator.Next()) != null;)
        {
            result.Add(IntsRef.DeepCopyOf(finiteString));
        }

        return result;
    }

    /// <summary>
    /// This method creates a random Automaton by generating states at multiple levels. At each level,
    /// a random number of states are created, and transitions are added between the states of the
    /// current and the previous level randomly, If the 'hasCycle' parameter is true, a transition is
    /// added from the first state of the last level back to the initial state to create a cycle in the
    /// Automaton..
    /// </summary>
    /// <param name = "hasCycle">if true, the generated Automaton will have a cycle; if false, it won't have a
    ///     cycle.</param>
    /// <returns>a randomly generated Automaton instance.</returns>
    private Org.Apache.Lucene.Util.Automaton.Automaton GenerateRandomAutomaton(bool hasCycle)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = new Org.Apache.Lucene.Util.Automaton.Automaton();
        IList<int> lastLevelStates = new List();
        int initialState = a.CreateState();
        int maxLevel = Random().NextInt(4, 10);
        lastLevelStates.Add(initialState);
        for (int level = 1; level < maxLevel; level++)
        {
            int numStates = Random().NextInt(3, 10);
            IList<int> nextLevelStates = new List();
            for (int i = 0; i < numStates; i++)
            {
                int nextState = a.CreateState();
                nextLevelStates.Add(nextState);
            }

            foreach (int lastState in lastLevelStates)
            {
                foreach (int nextState in nextLevelStates)
                {
                    // if hasCycle is enabled, we will always add a transition, so we could make sure the
                    // generated Automaton has a cycle.
                    if (hasCycle || Random().NextInt(7) >= 1)
                    {
                        a.AddTransition(lastState, nextState, Random().NextInt(10));
                    }
                }
            }

            lastLevelStates = nextLevelStates;
        }

        if (hasCycle)
        {
            int lastState = lastLevelStates[0];
            a.AddTransition(lastState, initialState, Random().NextInt(10));
        }

        a.FinishState();
        return a;
    }

    public virtual void TestRepeat()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton emptyLanguage = Automata.MakeEmpty();
        AssertSame(emptyLanguage, Operations.Repeat(emptyLanguage));
        Org.Apache.Lucene.Util.Automaton.Automaton emptyString = Automata.MakeEmptyString();
        AssertSame(emptyString, Operations.Repeat(emptyString));
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeChar('a');
        Org.Apache.Lucene.Util.Automaton.Automaton @as = new Org.Apache.Lucene.Util.Automaton.Automaton();
        @as.CreateState();
        @as.SetAccept(0, true);
        @as.AddTransition(0, 0, 'a');
        @as.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(@as, Operations.Repeat(a)));
        AssertSame(@as, Operations.Repeat(@as));
        Org.Apache.Lucene.Util.Automaton.Automaton aOrEmpty = new Org.Apache.Lucene.Util.Automaton.Automaton();
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(0, true);
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(1, true);
        aOrEmpty.AddTransition(0, 1, 'a');
        AssertTrue(AutomatonTestUtil.SameLanguage(@as, Operations.Repeat(aOrEmpty)));
        Org.Apache.Lucene.Util.Automaton.Automaton ab = Automata.MakeString("ab");
        Org.Apache.Lucene.Util.Automaton.Automaton abs = new Org.Apache.Lucene.Util.Automaton.Automaton();
        abs.CreateState();
        abs.CreateState();
        abs.SetAccept(0, true);
        abs.AddTransition(0, 1, 'a');
        abs.FinishState();
        abs.AddTransition(1, 0, 'b');
        abs.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(abs, Operations.Repeat(ab)));
        AssertSame(abs, Operations.Repeat(abs));
        Org.Apache.Lucene.Util.Automaton.Automaton absThenC = Operations.Concatenate(abs, Automata.MakeChar('c'));
        Org.Apache.Lucene.Util.Automaton.Automaton absThenCs = new Org.Apache.Lucene.Util.Automaton.Automaton();
        absThenCs.CreateState();
        absThenCs.CreateState();
        absThenCs.CreateState();
        absThenCs.SetAccept(0, true);
        absThenCs.AddTransition(0, 1, 'a');
        absThenCs.AddTransition(0, 0, 'c');
        absThenCs.FinishState();
        absThenCs.AddTransition(1, 2, 'b');
        absThenCs.FinishState();
        absThenCs.AddTransition(2, 1, 'a');
        absThenCs.AddTransition(2, 0, 'c');
        absThenCs.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(absThenCs, Operations.Repeat(absThenC)));
        AssertSame(absThenCs, Operations.Repeat(absThenCs));
        Org.Apache.Lucene.Util.Automaton.Automaton aOrAb = new Org.Apache.Lucene.Util.Automaton.Automaton();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.SetAccept(1, true);
        aOrAb.SetAccept(2, true);
        aOrAb.AddTransition(0, 1, 'a');
        aOrAb.FinishState();
        aOrAb.AddTransition(1, 2, 'b');
        aOrAb.FinishState();
        Org.Apache.Lucene.Util.Automaton.Automaton aOrAbs = new Org.Apache.Lucene.Util.Automaton.Automaton();
        aOrAbs.CreateState();
        aOrAbs.CreateState();
        aOrAbs.SetAccept(0, true);
        aOrAbs.AddTransition(0, 0, 'a');
        aOrAbs.AddTransition(0, 1, 'a');
        aOrAbs.FinishState();
        aOrAbs.AddTransition(1, 0, 'b');
        aOrAbs.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(aOrAbs, int.MaxValue), Operations.Determinize(Operations.Repeat(aOrAb), int.MaxValue)));
    }

    public virtual void TestDuelRepeat()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton repeat1 = Operations.Determinize(Operations.Repeat(a), int.MaxValue);
            Org.Apache.Lucene.Util.Automaton.Automaton repeat2 = Operations.Determinize(NaiveRepeat(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#repeat, before we improved it to generate
    // simpler automata in some common cases.
    private static Org.Apache.Lucene.Util.Automaton.Automaton NaiveRepeat(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        if (a.GetNumStates() == 0)
        {
            return a;
        }

        Automaton.Builder builder = new Automaton.Builder();
        // Create the initial state, which is accepted
        builder.CreateState();
        builder.SetAccept(0, true);
        builder.Copy(a);
        Transition t = new Transition();
        int count = a.InitTransition(0, t);
        for (int i = 0; i < count; i++)
        {
            a.GetNextTransition(t);
            builder.AddTransition(0, t.dest + 1, t.min, t.max);
        }

        int numStates = a.GetNumStates();
        for (int s = 0; s < numStates; s++)
        {
            if (a.IsAccept(s))
            {
                count = a.InitTransition(0, t);
                for (int i = 0; i < count; i++)
                {
                    a.GetNextTransition(t);
                    builder.AddTransition(s + 1, t.dest + 1, t.min, t.max);
                }
            }
        }

        return builder.Finish();
    }

    public virtual void TestOptional()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeChar('a');
        Org.Apache.Lucene.Util.Automaton.Automaton optionalA = new Org.Apache.Lucene.Util.Automaton.Automaton();
        optionalA.CreateState();
        optionalA.SetAccept(0, true);
        optionalA.FinishState();
        optionalA.CreateState();
        optionalA.SetAccept(1, true);
        optionalA.AddTransition(0, 1, 'a');
        optionalA.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Optional(a), optionalA));
        AssertSame(optionalA, Operations.Optional(optionalA));
        // Now test an automaton that has a transition to state 0. a(ba)*
        a = new Org.Apache.Lucene.Util.Automaton.Automaton();
        a.CreateState();
        a.CreateState();
        a.SetAccept(1, true);
        a.AddTransition(0, 1, 'a');
        a.FinishState();
        a.AddTransition(1, 0, 'b');
        a.FinishState();
        optionalA = new Org.Apache.Lucene.Util.Automaton.Automaton();
        optionalA.CreateState();
        optionalA.SetAccept(0, true);
        optionalA.CreateState();
        optionalA.CreateState();
        optionalA.SetAccept(2, true);
        optionalA.AddTransition(0, 2, 'a');
        optionalA.FinishState();
        optionalA.AddTransition(1, 2, 'a');
        optionalA.FinishState();
        optionalA.AddTransition(2, 1, 'b');
        optionalA.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Optional(a), optionalA));
        AssertSame(optionalA, Operations.Optional(optionalA));
    }

    public virtual void TestDuelOptional()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton repeat1 = Operations.Determinize(Operations.Optional(a), int.MaxValue);
            Org.Apache.Lucene.Util.Automaton.Automaton repeat2 = Operations.Determinize(NaiveOptional(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#optional, before we improved it to generate
    // simpler automata in some common cases.
    private static Org.Apache.Lucene.Util.Automaton.Automaton NaiveOptional(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton result = new Org.Apache.Lucene.Util.Automaton.Automaton();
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
}
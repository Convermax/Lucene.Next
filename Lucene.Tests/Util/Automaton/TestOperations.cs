using static Lucene.Util.Automaton.Operations;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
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

namespace Lucene.Util.Automaton;
public class TestOperations : LuceneTestCase
{
    /// <summary>
    /// Test string union.
    /// </summary>
    public virtual void TestStringUnion()
    {
        IList<BytesRef> strings = new List<BytesRef>();
        for (int i = RandomNumbers.RandomIntBetween(Random(), 0, 1000); --i >= 0;)
        {
            strings.Add(new BytesRef(TestUtil.RandomUnicodeString(Random())));
        }

        Collections.Sort(strings);
        Lucene.Util.Automaton.Automaton union = Automata.MakeStringUnion(strings);
        AssertTrue(union.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(union));
        Lucene.Util.Automaton.Automaton naiveUnion = NaiveUnion(strings);
        AssertTrue(naiveUnion.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(naiveUnion));
        AssertTrue(AutomatonTestUtil.SameLanguage(union, naiveUnion));
    }

    private static Lucene.Util.Automaton.Automaton NaiveUnion(IList<BytesRef> strings)
    {
        Lucene.Util.Automaton.Automaton[] eachIndividual = new Lucene.Util.Automaton.Automaton[strings.Count];
        int i = 0;
        foreach (BytesRef bref in strings)
        {
            eachIndividual[i++] = Automata.MakeString(bref.Utf8ToString());
        }

        return Operations.Determinize(Operations.Union(DummyArrays.AsList(eachIndividual)), DEFAULT_DETERMINIZE_WORK_LIMIT);
    }

    /// <summary>
    /// Test concatenation with empty language returns empty
    /// </summary>
    public virtual void TestEmptyLanguageConcatenate()
    {
        Lucene.Util.Automaton.Automaton concat = Operations.Concatenate(List.Of(Automata.MakeString("a"), Automata.MakeEmpty()));
        AutomatonTestUtil.AssertMinimalDFA(concat);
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
        Lucene.Util.Automaton.Automaton a = GenerateRandomAutomaton(true);
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TopoSortStates(a)));
        AssertTrue(exc.GetMessage().Contains("Input automaton has a cycle"));
    }

    public virtual void TestTopoSortStates()
    {
        Lucene.Util.Automaton.Automaton a = GenerateRandomAutomaton(false);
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
        Lucene.Util.Automaton.Automaton singleton = Automata.MakeString("");
        Lucene.Util.Automaton.Automaton expandedSingleton = singleton;
        // an NFA (two transitions for 't' from initial state)
        Lucene.Util.Automaton.Automaton nfa = Operations.Union(List.Of(Automata.MakeString("this"), Automata.MakeString("three")));
        AutomatonTestUtil.AssertCleanNFA(nfa);
        Lucene.Util.Automaton.Automaton concat1 = Operations.Concatenate(List.Of(expandedSingleton, nfa));
        AutomatonTestUtil.AssertCleanNFA(concat1);
        Lucene.Util.Automaton.Automaton concat2 = Operations.Concatenate(List.Of(singleton, nfa));
        AutomatonTestUtil.AssertCleanNFA(concat2);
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
            string text = AutomatonTestUtil.RandomRegexp(Random());
            RegExp re = new RegExp(text, RegExp.NONE);
            // System.out.println("TEST i=" + i + " re=" + re);
            Lucene.Util.Automaton.Automaton a = Operations.Determinize(re.ToAutomaton(), DEFAULT_DETERMINIZE_WORK_LIMIT);
            AssertFalse("empty: " + text, Operations.IsEmpty(a));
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
                    DummySystem.@out.Println("regexp: " + re);
                    if (acc != null)
                    {
                        DummySystem.@out.Println("fail acc re=" + re + " count=" + acc.Length);
                        for (int k = 0; k < acc.Length; k++)
                        {
                            DummySystem.@out.Println("  " + Integer.ToHexString(acc[k]));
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
        Lucene.Util.Automaton.Automaton a = Operations.Union(List.Of(Automata.MakeString(bigString1), Automata.MakeString(bigString2)));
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
        Lucene.Util.Automaton.Automaton tricky = Operations.Repeat(Operations.Union(List.Of(Automata.MakeCharRange(Character.MIN_CODE_POINT, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT))));
        AssertTrue(Operations.IsTotal(tricky));
        // not total, but close
        Lucene.Util.Automaton.Automaton tricky2 = Operations.Repeat(Operations.Union(List.Of(Automata.MakeCharRange(Character.MIN_CODE_POINT + 1, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT))));
        AssertFalse(Operations.IsTotal(tricky2));
        Lucene.Util.Automaton.Automaton tricky3 = Operations.Repeat(Operations.Union(List.Of(Automata.MakeCharRange(Character.MIN_CODE_POINT, 99), Automata.MakeCharRange(101, Character.MAX_CODE_POINT))));
        AssertFalse(Operations.IsTotal(tricky3));
        Lucene.Util.Automaton.Automaton tricky4 = Operations.Repeat(Operations.Union(List.Of(Automata.MakeCharRange(Character.MIN_CODE_POINT, 100), Automata.MakeCharRange(101, Character.MAX_CODE_POINT - 1))));
        AssertFalse(Operations.IsTotal(tricky4));
    }

    /// <summary>
    /// Returns the set of all accepted strings.
    /// 
    /// <p>This method exist just to ease testing. For production code directly use {@link
    /// FiniteStringsIterator} instead.
    /// </summary>
    /// <remarks>@seeFiniteStringsIterator</remarks>
    public static HashSet<IntsRef> GetFiniteStrings(Lucene.Util.Automaton.Automaton a)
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
    public static HashSet<IntsRef> GetFiniteStrings(Lucene.Util.Automaton.Automaton a, int limit)
    {
        return GetFiniteStrings(new LimitedFiniteStringsIterator(a, limit));
    }

    /// <summary>
    /// Get all finite strings of an iterator.
    /// </summary>
    private static HashSet<IntsRef> GetFiniteStrings(FiniteStringsIterator iterator)
    {
        HashSet<IntsRef> result = new HashSet<IntsRef>();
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
    private Lucene.Util.Automaton.Automaton GenerateRandomAutomaton(bool hasCycle)
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        IList<int> lastLevelStates = new List<int>();
        int initialState = a.CreateState();
        int maxLevel = Random().NextInt(4, 10);
        lastLevelStates.Add(initialState);
        for (int level = 1; level < maxLevel; level++)
        {
            int numStates = Random().NextInt(3, 10);
            IList<int> nextLevelStates = new List<int>();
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

    public virtual void TestRepeatEmptyLanguage()
    {
        Lucene.Util.Automaton.Automaton expected = Automata.MakeEmpty();
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, actual);
    }

    public virtual void TestRepeatEmptyString()
    {
        Lucene.Util.Automaton.Automaton expected = Automata.MakeEmptyString();
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, actual);
    }

    public virtual void TestRepeatChar()
    {
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(Automata.MakeChar('a'));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 0, 'a');
        expected.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalChar()
    {
        Lucene.Util.Automaton.Automaton aOrEmpty = new Lucene.Util.Automaton.Automaton();
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(0, true);
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(1, true);
        aOrEmpty.AddTransition(0, 1, 'a');
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(aOrEmpty);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'));
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatTwoChar()
    {
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(Automata.MakeString("ab"));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalTwoChar()
    {
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeString("ab"));
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatConcatenation()
    {
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 1, 'a');
        expected.AddTransition(0, 0, 'c');
        expected.FinishState();
        expected.AddTransition(1, 2, 'b');
        expected.FinishState();
        expected.AddTransition(2, 1, 'a');
        expected.AddTransition(2, 0, 'c');
        expected.FinishState();
        Lucene.Util.Automaton.Automaton abs = Operations.Repeat(Automata.MakeString("ab"));
        Lucene.Util.Automaton.Automaton absThenC = Operations.Concatenate(List.Of(abs, Automata.MakeChar('c')));
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(absThenC);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalConcatenation()
    {
        Lucene.Util.Automaton.Automaton abs = Operations.Repeat(Automata.MakeString("ab"));
        Lucene.Util.Automaton.Automaton absThenC = Operations.Concatenate(List.Of(abs, Automata.MakeChar('c')));
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(absThenC);
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, Operations.Repeat(actual));
    }

    public virtual void TestRepeatConcatenateOptional()
    {
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 0, 'a');
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        expected = Operations.Determinize(expected, int.MaxValue);
        Lucene.Util.Automaton.Automaton aOrAb = new Lucene.Util.Automaton.Automaton();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.SetAccept(1, true);
        aOrAb.SetAccept(2, true);
        aOrAb.AddTransition(0, 1, 'a');
        aOrAb.FinishState();
        aOrAb.AddTransition(1, 2, 'b');
        aOrAb.FinishState();
        Lucene.Util.Automaton.Automaton actual = Operations.Repeat(aOrAb);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMergeAcceptStatesWithNoTransition()
    {
        Lucene.Util.Automaton.Automaton emptyLanguage = Automata.MakeEmpty();
        AssertSame(emptyLanguage, Operations.MergeAcceptStatesWithNoTransition(emptyLanguage));
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("a");
        AssertSame(a, Operations.MergeAcceptStatesWithNoTransition(a));
        // All accept states get combined
        Lucene.Util.Automaton.Automaton aOrC = new Lucene.Util.Automaton.Automaton();
        aOrC.CreateState();
        aOrC.CreateState();
        aOrC.CreateState();
        aOrC.AddTransition(0, 1, 'a');
        aOrC.SetAccept(1, true);
        aOrC.AddTransition(0, 2, 'c');
        aOrC.SetAccept(2, true);
        Lucene.Util.Automaton.Automaton aOrCSingleAcceptState = Operations.MergeAcceptStatesWithNoTransition(aOrC);
        AssertEquals(1, aOrCSingleAcceptState.GetAcceptStates().Cardinality());
        AssertTrue(AutomatonTestUtil.SameLanguage(aOrC, aOrCSingleAcceptState));
        // Two accept states get combined, but not the 3rd one since it has an outgoing transition
        Lucene.Util.Automaton.Automaton aOrCOrXStar = new Lucene.Util.Automaton.Automaton();
        aOrCOrXStar.CreateState();
        aOrCOrXStar.CreateState();
        aOrCOrXStar.CreateState();
        aOrCOrXStar.CreateState();
        aOrCOrXStar.AddTransition(0, 1, 'a');
        aOrCOrXStar.SetAccept(1, true);
        aOrCOrXStar.AddTransition(0, 2, 'c');
        aOrCOrXStar.SetAccept(2, true);
        aOrCOrXStar.AddTransition(0, 3, 'x');
        aOrCOrXStar.AddTransition(3, 3, 'x');
        aOrCOrXStar.SetAccept(3, true);
        Lucene.Util.Automaton.Automaton aOrCOrXStarSingleAcceptState = Operations.MergeAcceptStatesWithNoTransition(aOrCOrXStar);
        AssertEquals(2, aOrCOrXStarSingleAcceptState.GetAcceptStates().Cardinality());
        AssertTrue(AutomatonTestUtil.SameLanguage(aOrCOrXStar, aOrCOrXStarSingleAcceptState));
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            // sameLanguage requires a deterministic automaton
            Lucene.Util.Automaton.Automaton expected = Operations.Determinize(AutomatonTestUtil.RandomAutomaton(Random()), int.MaxValue);
            Lucene.Util.Automaton.Automaton actual = Operations.MergeAcceptStatesWithNoTransition(expected);
            AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
        }
    }

    public virtual void TestDuelRepeat()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Lucene.Util.Automaton.Automaton repeat1 = Operations.Determinize(Operations.Repeat(a), int.MaxValue);
            Lucene.Util.Automaton.Automaton repeat2 = Operations.Determinize(NaiveRepeat(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#repeat, before we improved it to generate
    // simpler automata in some common cases.
    private static Lucene.Util.Automaton.Automaton NaiveRepeat(Lucene.Util.Automaton.Automaton a)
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
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.FinishState();
        expected.CreateState();
        expected.SetAccept(1, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        Lucene.Util.Automaton.Automaton actual = Operations.Optional(Automata.MakeChar('a'));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestOptionalOptional()
    {
        Lucene.Util.Automaton.Automaton expected = Operations.Optional(Automata.MakeChar('a'));
        Lucene.Util.Automaton.Automaton actual = Operations.Optional(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    // test an automaton that has a transition to state 0. a(ba)*
    public virtual void TestOptionalAcceptsState0()
    {
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(2, true);
        expected.AddTransition(0, 2, 'a');
        expected.FinishState();
        expected.AddTransition(1, 2, 'a');
        expected.FinishState();
        expected.AddTransition(2, 1, 'b');
        expected.FinishState();
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.CreateState();
        a.CreateState();
        a.SetAccept(1, true);
        a.AddTransition(0, 1, 'a');
        a.FinishState();
        a.AddTransition(1, 0, 'b');
        a.FinishState();
        Lucene.Util.Automaton.Automaton actual = Operations.Optional(a);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestOptionalOptionalAcceptsState0()
    {
        Lucene.Util.Automaton.Automaton expected = new Lucene.Util.Automaton.Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(1, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        expected = Operations.Optional(expected);
        Lucene.Util.Automaton.Automaton actual = Operations.Optional(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestDuelOptional()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Lucene.Util.Automaton.Automaton repeat1 = Operations.Determinize(Operations.Optional(a), int.MaxValue);
            Lucene.Util.Automaton.Automaton repeat2 = Operations.Determinize(NaiveOptional(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#optional, before we improved it to generate
    // simpler automata in some common cases.
    private static Lucene.Util.Automaton.Automaton NaiveOptional(Lucene.Util.Automaton.Automaton a)
    {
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
}
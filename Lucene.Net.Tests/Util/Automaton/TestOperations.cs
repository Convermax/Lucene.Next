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
        AssertTrue(Operations.SameLanguage(union, naiveUnion));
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
        Arrays.Fill(stateMap, -1);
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
        AssertTrue(Operations.SameLanguage(Operations.Determinize(concat1, 100), Operations.Determinize(concat2, 100)));
        AssertTrue(Operations.SameLanguage(Operations.Determinize(nfa, 100), Operations.Determinize(concat1, 100)));
        AssertTrue(Operations.SameLanguage(Operations.Determinize(nfa, 100), Operations.Determinize(concat2, 100)));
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
                    Console.WriteLine("regexp: " + re);
                    if (acc != null)
                    {
                        Console.WriteLine("fail acc re=" + re + " count=" + acc.Length);
                        for (int k = 0; k < acc.Length; k++)
                        {
                            Console.WriteLine("  " + Integer.ToHexString(acc[k]));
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
}
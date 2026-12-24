using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using static Lucene.Util.Automaton.Operations;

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
        Automaton union = Automata.MakeStringUnion(strings);
        AssertTrue(union.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(union));
        Automaton naiveUnion = NaiveUnion(strings);
        AssertTrue(naiveUnion.IsDeterministic());
        AssertFalse(Operations.HasDeadStatesFromInitial(naiveUnion));
        AssertTrue(AutomatonTestUtil.SameLanguage(union, naiveUnion));
    }

    private static Automaton NaiveUnion(IList<BytesRef> strings)
    {
        Automaton[] eachIndividual = new Automaton[strings.Count];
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
        Automaton concat = Operations.Concatenate(ListUtils.Of(Automata.MakeString("a"), Automata.MakeEmpty()));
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
        Automaton a = GenerateRandomAutomaton(true);
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TopoSortStates(a)));
        AssertTrue(exc.GetMessage().Contains("Input automaton has a cycle"));
    }

    public virtual void TestTopoSortStates()
    {
        Automaton a = GenerateRandomAutomaton(false);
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
        Automaton singleton = Automata.MakeString("");
        Automaton expandedSingleton = singleton;
        // an NFA (two transitions for 't' from initial state)
        Automaton nfa = Operations.Union(ListUtils.Of(Automata.MakeString("this"), Automata.MakeString("three")));
        AutomatonTestUtil.AssertCleanNFA(nfa);
        Automaton concat1 = Operations.Concatenate(ListUtils.Of(expandedSingleton, nfa));
        AutomatonTestUtil.AssertCleanNFA(concat1);
        Automaton concat2 = Operations.Concatenate(ListUtils.Of(singleton, nfa));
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
            Automaton a = Operations.Determinize(re.ToAutomaton(), DEFAULT_DETERMINIZE_WORK_LIMIT);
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
                    JavaSystem.@out.Println("regexp: " + re);
                    if (acc != null)
                    {
                        JavaSystem.@out.Println("fail acc re=" + re + " count=" + acc.Length);
                        for (int k = 0; k < acc.Length; k++)
                        {
                            JavaSystem.@out.Println("  " + Integer.ToHexString(acc[k]));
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
        string bigString1 = new string(chars);
        TestUtil.RandomFixedLengthUnicodeString(Random(), chars, 0, chars.Length);
        string bigString2 = new string(chars);
        Automaton a = Operations.Union(ListUtils.Of(Automata.MakeString(bigString1), Automata.MakeString(bigString2)));
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => AutomatonTestUtil.IsFinite(a)));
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
        Automaton tricky = Operations.Repeat(Operations.Union(ListUtils.Of(Automata.MakeCharRange(0x000000, 100), Automata.MakeCharRange(101, 0x10FFFF))));
        AssertTrue(Operations.IsTotal(tricky));
        // not total, but close
        Automaton tricky2 = Operations.Repeat(Operations.Union(ListUtils.Of(Automata.MakeCharRange(0x000000 + 1, 100), Automata.MakeCharRange(101, 0x10FFFF))));
        AssertFalse(Operations.IsTotal(tricky2));
        Automaton tricky3 = Operations.Repeat(Operations.Union(ListUtils.Of(Automata.MakeCharRange(0x000000, 99), Automata.MakeCharRange(101, 0x10FFFF))));
        AssertFalse(Operations.IsTotal(tricky3));
        Automaton tricky4 = Operations.Repeat(Operations.Union(ListUtils.Of(Automata.MakeCharRange(0x000000, 100), Automata.MakeCharRange(101, 0x10FFFF - 1))));
        AssertFalse(Operations.IsTotal(tricky4));
    }

    /// <summary>
    /// Returns the set of all accepted strings.
    ///
    /// <p>This method exist just to ease testing. For production code directly use {@link
    /// FiniteStringsIterator} instead.
    /// </summary>
    /// <remarks>@seeFiniteStringsIterator</remarks>
    public static HashSet<IntsRef> GetFiniteStrings(Automaton a)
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
    public static HashSet<IntsRef> GetFiniteStrings(Automaton a, int limit)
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
    private Automaton GenerateRandomAutomaton(bool hasCycle)
    {
        Automaton a = new Automaton();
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
        Automaton expected = Automata.MakeEmpty();
        Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, actual);
    }

    public virtual void TestRepeatEmptyString()
    {
        Automaton expected = Automata.MakeEmptyString();
        Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, actual);
    }

    public virtual void TestRepeatChar()
    {
        Automaton actual = Operations.Repeat(Automata.MakeChar('a'));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Automaton expected = new Automaton();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 0, 'a');
        expected.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalChar()
    {
        Automaton aOrEmpty = new Automaton();
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(0, true);
        aOrEmpty.CreateState();
        aOrEmpty.SetAccept(1, true);
        aOrEmpty.AddTransition(0, 1, 'a');
        Automaton actual = Operations.Repeat(aOrEmpty);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Automaton expected = Operations.Repeat(Automata.MakeChar('a'));
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatTwoChar()
    {
        Automaton expected = new Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        Automaton actual = Operations.Repeat(Automata.MakeString("ab"));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalTwoChar()
    {
        Automaton expected = Operations.Repeat(Automata.MakeString("ab"));
        Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatConcatenation()
    {
        Automaton expected = new Automaton();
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
        Automaton abs = Operations.Repeat(Automata.MakeString("ab"));
        Automaton absThenC = Operations.Concatenate(ListUtils.Of(abs, Automata.MakeChar('c')));
        Automaton actual = Operations.Repeat(absThenC);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestRepeatOptionalConcatenation()
    {
        Automaton abs = Operations.Repeat(Automata.MakeString("ab"));
        Automaton absThenC = Operations.Concatenate(ListUtils.Of(abs, Automata.MakeChar('c')));
        Automaton expected = Operations.Repeat(absThenC);
        Automaton actual = Operations.Repeat(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertSame(expected, Operations.Repeat(actual));
    }

    public virtual void TestRepeatConcatenateOptional()
    {
        Automaton expected = new Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.AddTransition(0, 0, 'a');
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        expected = Operations.Determinize(expected, int.MaxValue);
        Automaton aOrAb = new Automaton();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.CreateState();
        aOrAb.SetAccept(1, true);
        aOrAb.SetAccept(2, true);
        aOrAb.AddTransition(0, 1, 'a');
        aOrAb.FinishState();
        aOrAb.AddTransition(1, 2, 'b');
        aOrAb.FinishState();
        Automaton actual = Operations.Repeat(aOrAb);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMergeAcceptStatesWithNoTransition()
    {
        Automaton emptyLanguage = Automata.MakeEmpty();
        AssertSame(emptyLanguage, Operations.MergeAcceptStatesWithNoTransition(emptyLanguage));
        Automaton a = Automata.MakeString("a");
        AssertSame(a, Operations.MergeAcceptStatesWithNoTransition(a));
        // All accept states get combined
        Automaton aOrC = new Automaton();
        aOrC.CreateState();
        aOrC.CreateState();
        aOrC.CreateState();
        aOrC.AddTransition(0, 1, 'a');
        aOrC.SetAccept(1, true);
        aOrC.AddTransition(0, 2, 'c');
        aOrC.SetAccept(2, true);
        Automaton aOrCSingleAcceptState = Operations.MergeAcceptStatesWithNoTransition(aOrC);
        AssertEquals(1, aOrCSingleAcceptState.GetAcceptStates().Cardinality());
        AssertTrue(AutomatonTestUtil.SameLanguage(aOrC, aOrCSingleAcceptState));
        // Two accept states get combined, but not the 3rd one since it has an outgoing transition
        Automaton aOrCOrXStar = new Automaton();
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
        Automaton aOrCOrXStarSingleAcceptState = Operations.MergeAcceptStatesWithNoTransition(aOrCOrXStar);
        AssertEquals(2, aOrCOrXStarSingleAcceptState.GetAcceptStates().Cardinality());
        AssertTrue(AutomatonTestUtil.SameLanguage(aOrCOrXStar, aOrCOrXStarSingleAcceptState));
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            // sameLanguage requires a deterministic automaton
            Automaton expected = Operations.Determinize(AutomatonTestUtil.RandomAutomaton(Random()), int.MaxValue);
            Automaton actual = Operations.MergeAcceptStatesWithNoTransition(expected);
            AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
        }
    }

    public virtual void TestDuelRepeat()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Automaton repeat1 = Operations.Determinize(Operations.Repeat(a), int.MaxValue);
            Automaton repeat2 = Operations.Determinize(NaiveRepeat(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#repeat, before we improved it to generate
    // simpler automata in some common cases.
    private static Automaton NaiveRepeat(Automaton a)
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
        Automaton expected = new Automaton();
        expected.CreateState();
        expected.SetAccept(0, true);
        expected.FinishState();
        expected.CreateState();
        expected.SetAccept(1, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        Automaton actual = Operations.Optional(Automata.MakeChar('a'));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestOptionalOptional()
    {
        Automaton expected = Operations.Optional(Automata.MakeChar('a'));
        Automaton actual = Operations.Optional(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    // test an automaton that has a transition to state 0. a(ba)*
    public virtual void TestOptionalAcceptsState0()
    {
        Automaton expected = new Automaton();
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
        Automaton a = new Automaton();
        a.CreateState();
        a.CreateState();
        a.SetAccept(1, true);
        a.AddTransition(0, 1, 'a');
        a.FinishState();
        a.AddTransition(1, 0, 'b');
        a.FinishState();
        Automaton actual = Operations.Optional(a);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestOptionalOptionalAcceptsState0()
    {
        Automaton expected = new Automaton();
        expected.CreateState();
        expected.CreateState();
        expected.SetAccept(1, true);
        expected.AddTransition(0, 1, 'a');
        expected.FinishState();
        expected.AddTransition(1, 0, 'b');
        expected.FinishState();
        expected = Operations.Optional(expected);
        Automaton actual = Operations.Optional(expected);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestDuelOptional()
    {
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Automaton repeat1 = Operations.Determinize(Operations.Optional(a), int.MaxValue);
            Automaton repeat2 = Operations.Determinize(NaiveOptional(a), int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(repeat1, repeat2));
        }
    }

    // This is the original implementation of Operations#optional, before we improved it to generate
    // simpler automata in some common cases.
    private static Automaton NaiveOptional(Automaton a)
    {
        Automaton result = new Automaton();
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

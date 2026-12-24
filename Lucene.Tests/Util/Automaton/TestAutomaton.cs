using System.Text;
using J2N;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using static Lucene.Tests.Util.Automaton.AutomatonTestUtil;
using static Lucene.Util.Automaton.Operations;
using TestUtil = Lucene.Tests.Util.TestUtil;

namespace Lucene.Util.Automaton;

public class TestAutomaton : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int start = a.CreateState();
        int x = a.CreateState();
        int y = a.CreateState();
        int end = a.CreateState();
        a.SetAccept(end, true);
        a.AddTransition(start, x, 'a', 'a');
        a.AddTransition(start, end, 'd', 'd');
        a.AddTransition(x, y, 'b', 'b');
        a.AddTransition(y, end, 'c', 'c');
        a.FinishState();
    }

    public virtual void TestReduceBasic()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int start = a.CreateState();
        int end = a.CreateState();
        a.SetAccept(end, true);
        // Should collapse to a-b:
        a.AddTransition(start, end, 'a', 'a');
        a.AddTransition(start, end, 'b', 'b');
        a.AddTransition(start, end, 'm', 'm');
        // Should collapse to x-y:
        a.AddTransition(start, end, 'x', 'x');
        a.AddTransition(start, end, 'y', 'y');
        a.FinishState();
        AssertEquals(3, a.GetNumTransitions(start));
        Transition scratch = new Transition();
        a.InitTransition(start, scratch);
        a.GetNextTransition(scratch);
        AssertEquals('a', scratch.min);
        AssertEquals('b', scratch.max);
        a.GetNextTransition(scratch);
        AssertEquals('m', scratch.min);
        AssertEquals('m', scratch.max);
        a.GetNextTransition(scratch);
        AssertEquals('x', scratch.min);
        AssertEquals('y', scratch.max);
    }

    public virtual void TestSameLanguage()
    {
        Lucene.Util.Automaton.Automaton a1 = Automata.MakeString("foobar");
        Lucene.Util.Automaton.Automaton a2 = Operations.Concatenate(ListUtils.Of(Automata.MakeString("foo"), Automata.MakeString("bar")));
        AssertTrue(AutomatonTestUtil.SameLanguage(a1, a2));
    }

    public virtual void TestCommonPrefixString()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("foobar"), Automata.MakeAnyString()));
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertEquals("foobar", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixEmpty()
    {
        AssertEquals("", Operations.GetCommonPrefix(Automata.MakeEmpty()));
    }

    public virtual void TestCommonPrefixEmptyString()
    {
        AssertEquals("", Operations.GetCommonPrefix(Automata.MakeEmptyString()));
    }

    public virtual void TestCommonPrefixAny()
    {
        AssertEquals("", Operations.GetCommonPrefix(Automata.MakeAnyString()));
    }

    public virtual void TestCommonPrefixRange()
    {
        AssertEquals("", Operations.GetCommonPrefix(Automata.MakeCharRange('a', 'b')));
    }

    public virtual void TestAlternatives()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeChar('a');
        Lucene.Util.Automaton.Automaton c = Automata.MakeChar('c');
        AssertEquals("", Operations.GetCommonPrefix(Operations.Union(ListUtils.Of(a, c))));
    }

    public virtual void TestCommonPrefixLeadingWildcard()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeAnyChar(), Automata.MakeString("boo")));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertEquals("", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixTrailingWildcard()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("boo"), Automata.MakeAnyChar()));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertEquals("boo", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixLeadingKleenStar()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeAnyString(), Automata.MakeString("boo")));
        AutomatonTestUtil.AssertCleanNFA(a);
        AssertEquals("", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixTrailingKleenStar()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("boo"), Automata.MakeAnyString()));
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertEquals("boo", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixOptional()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int fini = a.CreateState();
        a.SetAccept(init, true);
        a.SetAccept(fini, true);
        a.AddTransition(init, fini, 'm');
        a.AddTransition(fini, fini, 'm');
        a.FinishState();
        AssertEquals("", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixNFA()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int medial = a.CreateState();
        int fini = a.CreateState();
        a.SetAccept(fini, true);
        a.AddTransition(init, medial, 'm');
        a.AddTransition(init, fini, 'm');
        a.AddTransition(medial, fini, 'o');
        a.FinishState();
        AssertEquals("m", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixNFAInfinite()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int medial = a.CreateState();
        int fini = a.CreateState();
        a.SetAccept(fini, true);
        a.AddTransition(init, medial, 'm');
        a.AddTransition(init, fini, 'm');
        a.AddTransition(medial, fini, 'm');
        a.AddTransition(fini, fini, 'm');
        a.FinishState();
        AssertEquals("m", Operations.GetCommonPrefix(a));
    }

    public virtual void TestCommonPrefixUnicode()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("boo😂😂😂"), Automata.MakeAnyChar()));
        AssertEquals("boo😂😂😂", Operations.GetCommonPrefix(a));
    }

    public virtual void TestConcatenate1()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("m"), Automata.MakeAnyString()));
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertTrue(Operations.Run(a, "m"));
        AssertTrue(Operations.Run(a, "me"));
        AssertTrue(Operations.Run(a, "me too"));
    }

    public virtual void TestConcatenate2()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(DummyArrays.AsList(Automata.MakeString("m"), Automata.MakeAnyString(), Automata.MakeString("n"), Automata.MakeAnyString()));
        AutomatonTestUtil.AssertCleanNFA(a);
        a = Operations.Determinize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(Operations.Run(a, "mn"));
        AssertTrue(Operations.Run(a, "mone"));
        AssertFalse(Operations.Run(a, "m"));
        AssertFalse(AutomatonTestUtil.IsFinite(a));
    }

    public virtual void TestUnion1()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(DummyArrays.AsList(Automata.MakeString("foobar"), Automata.MakeString("barbaz")));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, "foobar"));
        AssertTrue(Operations.Run(a, "barbaz"));
        AssertMatches(a, "foobar", "barbaz");
    }

    public virtual void TestUnion2()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(DummyArrays.AsList(Automata.MakeString("foobar"), Automata.MakeString(""), Automata.MakeString("barbaz")));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, "foobar"));
        AssertTrue(Operations.Run(a, "barbaz"));
        AssertTrue(Operations.Run(a, ""));
        AssertMatches(a, "", "foobar", "barbaz");
    }

    public virtual void TestMinimizeSimple()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        Lucene.Util.Automaton.Automaton aMin = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(AutomatonTestUtil.SameLanguage(a, aMin));
    }

    public virtual void TestMinimize2()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(DummyArrays.AsList(Automata.MakeString("foobar"), Automata.MakeString("boobar")));
        Lucene.Util.Automaton.Automaton aMin = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(Operations.RemoveDeadStates(a), DEFAULT_DETERMINIZE_WORK_LIMIT), aMin));
    }

    public virtual void TestReverse()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        Lucene.Util.Automaton.Automaton ra = Operations.Reverse(a);
        AutomatonTestUtil.AssertMinimalDFA(a);
        Lucene.Util.Automaton.Automaton a2 = Operations.Reverse(ra);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertTrue(AutomatonTestUtil.SameLanguage(a, a2));
    }

    public virtual void TestOptional()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        Lucene.Util.Automaton.Automaton a2 = Operations.Optional(a);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertTrue(Operations.Run(a, "foobar"));
        AssertFalse(Operations.Run(a, ""));
        AssertTrue(Operations.Run(a2, "foobar"));
        AssertTrue(Operations.Run(a2, ""));
    }

    public virtual void TestRepeatAny()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("zee");
        Lucene.Util.Automaton.Automaton a2 = Operations.Repeat(a);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertTrue(Operations.Run(a2, ""));
        AssertTrue(Operations.Run(a2, "zee"));
        AssertTrue(Operations.Run(a2, "zeezee"));
        AssertTrue(Operations.Run(a2, "zeezeezee"));
    }

    public virtual void TestRepeatMin()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("zee");
        Lucene.Util.Automaton.Automaton a2 = Operations.Repeat(a, 2);
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a2);
        AssertFalse(Operations.Run(a2, ""));
        AssertFalse(Operations.Run(a2, "zee"));
        AssertTrue(Operations.Run(a2, "zeezee"));
        AssertTrue(Operations.Run(a2, "zeezeezee"));
    }

    public virtual void TestRepeatMinMax1()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("zee");
        Lucene.Util.Automaton.Automaton a2 = Operations.Repeat(a, 0, 2);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertTrue(Operations.Run(a2, ""));
        AssertTrue(Operations.Run(a2, "zee"));
        AssertTrue(Operations.Run(a2, "zeezee"));
        AssertFalse(Operations.Run(a2, "zeezeezee"));
    }

    public virtual void TestRepeatMinMax2()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("zee");
        Lucene.Util.Automaton.Automaton a2 = Operations.Repeat(a, 2, 4);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertFalse(Operations.Run(a2, ""));
        AssertFalse(Operations.Run(a2, "zee"));
        AssertTrue(Operations.Run(a2, "zeezee"));
        AssertTrue(Operations.Run(a2, "zeezeezee"));
        AssertTrue(Operations.Run(a2, "zeezeezeezee"));
        AssertFalse(Operations.Run(a2, "zeezeezeezeezee"));
    }

    public virtual void TestComplement()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("zee");
        Lucene.Util.Automaton.Automaton a2 = Operations.Complement(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AutomatonTestUtil.AssertMinimalDFA(a2);
        AssertTrue(Operations.Run(a2, ""));
        AssertFalse(Operations.Run(a2, "zee"));
        AssertTrue(Operations.Run(a2, "zeezee"));
        AssertTrue(Operations.Run(a2, "zeezeezee"));
    }

    public virtual void TestInterval()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeDecimalInterval(17, 100, 3);
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertFalse(Operations.Run(a, ""));
        AssertTrue(Operations.Run(a, "017"));
        AssertTrue(Operations.Run(a, "100"));
        AssertTrue(Operations.Run(a, "073"));
    }

    public virtual void TestCommonSuffix()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int fini = a.CreateState();
        a.SetAccept(init, true);
        a.SetAccept(fini, true);
        a.AddTransition(init, fini, 'm');
        a.AddTransition(fini, fini, 'm');
        a.FinishState();
        AssertEquals(0, Operations.GetCommonSuffixBytesRef(a).length);
    }

    public virtual void TestCommonSuffixEmpty()
    {
        AssertEquals(NewBytesRef(), Operations.GetCommonSuffixBytesRef(Automata.MakeEmpty()));
    }

    public virtual void TestCommonSuffixEmptyString()
    {
        AssertEquals(NewBytesRef(), Operations.GetCommonSuffixBytesRef(Automata.MakeEmptyString()));
    }

    public virtual void TestCommonSuffixTrailingWildcard()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("boo"), Automata.MakeAnyChar()));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertEquals(NewBytesRef(), Operations.GetCommonSuffixBytesRef(a));
    }

    public virtual void TestCommonSuffixLeadingKleenStar()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeAnyString(), Automata.MakeString("boo")));
        AutomatonTestUtil.AssertCleanNFA(a);
        AssertEquals(NewBytesRef("boo"), Operations.GetCommonSuffixBytesRef(a));
    }

    public virtual void TestCommonSuffixTrailingKleenStar()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("boo"), Automata.MakeAnyString()));
        // not minimal
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertEquals(NewBytesRef(), Operations.GetCommonSuffixBytesRef(a));
    }

    public virtual void TestCommonSuffixUnicode()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeAnyString(), Automata.MakeString("boo😂😂😂")));
        AutomatonTestUtil.AssertCleanNFA(a);
        Lucene.Util.Automaton.Automaton binary = new UTF32ToUTF8().Convert(a);
        AssertEquals(NewBytesRef("boo😂😂😂"), Operations.GetCommonSuffixBytesRef(binary));
    }

    public virtual void TestReverseRandom1()
    {
        int ITERS = AtLeast(100);
        for (int i = 0; i < ITERS; i++)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Lucene.Util.Automaton.Automaton ra = Operations.Reverse(a);
            Lucene.Util.Automaton.Automaton rra = Operations.Reverse(ra);
            AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(Operations.RemoveDeadStates(a), int.MaxValue), Operations.Determinize(Operations.RemoveDeadStates(rra), int.MaxValue)));
        }
    }

    public virtual void TestReverseRandom2()
    {
        int ITERS = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            // System.out.println("TEST: iter=" + iter);
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            if (Random().NextBoolean())
            {
                a = Operations.RemoveDeadStates(a);
            }

            Lucene.Util.Automaton.Automaton ra = Operations.Reverse(a);
            Lucene.Util.Automaton.Automaton rda = Operations.Determinize(ra, int.MaxValue);
            if (Operations.IsEmpty(a))
            {
                AssertTrue(Operations.IsEmpty(rda));
                continue;
            }

            RandomAcceptedStrings ras = new RandomAcceptedStrings(a);
            for (int iter2 = 0; iter2 < 20; iter2++)
            {
                // Find string accepted by original automaton
                int[] s = ras.GetRandomAcceptedString(Random());
                // Reverse it
                for (int j = 0; j < s.Length / 2; j++)
                {
                    int x = s[j];
                    s[j] = s[s.Length - j - 1];
                    s[s.Length - j - 1] = x;
                }

                // System.out.println("TEST:   iter2=" + iter2 + " s=" + DummyArrays.toString(s));
                // Make sure reversed automaton accepts it
                AssertTrue(Operations.Run(rda, new IntsRef(s, 0, s.Length)));
            }
        }
    }

    public virtual void TestAnyStringEmptyString()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeAnyString();
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, ""));
    }

    public virtual void TestBasicIsEmpty()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.CreateState();
        AssertTrue(Operations.IsEmpty(a));
    }

    public virtual void TestRemoveDeadTransitionsEmpty()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeEmpty();
        Lucene.Util.Automaton.Automaton a2 = Operations.RemoveDeadStates(a);
        AssertTrue(Operations.IsEmpty(a2));
    }

    public virtual void TestInvalidAddTransition()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s1 = a.CreateState();
        int s2 = a.CreateState();
        a.AddTransition(s1, s2, 'a');
        a.AddTransition(s2, s2, 'a');
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            a.AddTransition(s1, s2, 'b');
        }));
    }

    public virtual void TestBuilderRandom()
    {
        int ITERS = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            // Just get all transitions, shuffle, and build a new automaton with the same transitions:
            IList<Transition> allTrans = new List<Transition>();
            int numStates = a.GetNumStates();
            for (int s = 0; s < numStates; s++)
            {
                int count = a.GetNumTransitions(s);
                for (int i = 0; i < count; i++)
                {
                    Transition t = new Transition();
                    a.GetTransition(s, i, t);
                    allTrans.Add(t);
                }
            }

            Automaton.Builder builder = new Automaton.Builder();
            for (int i = 0; i < numStates; i++)
            {
                int s = builder.CreateState();
                builder.SetAccept(s, a.IsAccept(s));
            }

            Collections.Shuffle(allTrans, Random());
            foreach (Transition t in allTrans)
            {
                builder.AddTransition(t.source, t.dest, t.min, t.max);
            }

            AssertTrue(AutomatonTestUtil.SameLanguage(Operations.Determinize(Operations.RemoveDeadStates(a), int.MaxValue), Operations.Determinize(Operations.RemoveDeadStates(builder.Finish()), int.MaxValue)));
        }
    }

    public virtual void TestIsTotal()
    {
        AssertFalse(Operations.IsTotal(new Lucene.Util.Automaton.Automaton()));
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int fini = a.CreateState();
        a.SetAccept(fini, true);
        a.AddTransition(init, fini, Character.MinCodePoint, Character.MaxCodePoint);
        a.FinishState();
        AssertFalse(Operations.IsTotal(a));
        a.AddTransition(fini, fini, Character.MinCodePoint, Character.MaxCodePoint);
        a.FinishState();
        AssertFalse(Operations.IsTotal(a));
        a.SetAccept(init, true);
        AssertTrue(Operations.IsTotal(MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT)));
    }

    public virtual void TestMinimizeEmpty()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int fini = a.CreateState();
        a.AddTransition(init, fini, 'a');
        a.FinishState();
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertEquals(0, a.GetNumStates());
    }

    public virtual void TestMinus()
    {
        Lucene.Util.Automaton.Automaton a1 = Automata.MakeString("foobar");
        Lucene.Util.Automaton.Automaton a2 = Automata.MakeString("boobar");
        Lucene.Util.Automaton.Automaton a3 = Automata.MakeString("beebar");
        Lucene.Util.Automaton.Automaton a = Operations.Union(DummyArrays.AsList(a1, a2, a3));
        // this is why we have makeStringUnion()
        AutomatonTestUtil.AssertCleanNFA(a);
        AssertMatches(a, "foobar", "beebar", "boobar");
        Lucene.Util.Automaton.Automaton a4 = AutomatonTestUtil.Minus(a, a2, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AutomatonTestUtil.AssertCleanDFA(a4);
        AssertTrue(Operations.Run(a4, "foobar"));
        AssertFalse(Operations.Run(a4, "boobar"));
        AssertTrue(Operations.Run(a4, "beebar"));
        AssertMatches(a4, "foobar", "beebar");
        a4 = AutomatonTestUtil.Minus(a4, a1, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AutomatonTestUtil.AssertCleanDFA(a4);
        AssertFalse(Operations.Run(a4, "foobar"));
        AssertFalse(Operations.Run(a4, "boobar"));
        AssertTrue(Operations.Run(a4, "beebar"));
        AssertMatches(a4, "beebar");
        a4 = AutomatonTestUtil.Minus(a4, a3, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AutomatonTestUtil.AssertCleanDFA(a4);
        AssertFalse(Operations.Run(a4, "foobar"));
        AssertFalse(Operations.Run(a4, "boobar"));
        AssertFalse(Operations.Run(a4, "beebar"));
        AssertMatches(a4);
    }

    public virtual void TestOneInterval()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeDecimalInterval(999, 1032, 0);
        AutomatonTestUtil.AssertCleanNFA(a);
        a = Operations.Determinize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(Operations.Run(a, "0999"));
        AssertTrue(Operations.Run(a, "00999"));
        AssertTrue(Operations.Run(a, "000999"));
    }

    public virtual void TestAnotherInterval()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeDecimalInterval(1, 2, 0);
        AutomatonTestUtil.AssertCleanDFA(a);
        AssertTrue(Operations.Run(a, "01"));
    }

    public virtual void TestIntervalRandom()
    {
        int ITERS = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            int min = TestUtil.NextInt(Random(), 0, 100000);
            int max = TestUtil.NextInt(Random(), min, min + 100000);
            int digits;
            if (Random().NextBoolean())
            {
                digits = 0;
            }
            else
            {
                string s = Convert.ToString(max);
                digits = TestUtil.NextInt(Random(), s.Length, 2 * s.Length);
            }

            StringBuilder b = new StringBuilder();
            for (int i = 0; i < digits; i++)
            {
                b.Append('0');
            }

            string prefix = b.ToString();
            Lucene.Util.Automaton.Automaton a = Operations.Determinize(Automata.MakeDecimalInterval(min, max, digits), DEFAULT_DETERMINIZE_WORK_LIMIT);
            if (Random().NextBoolean())
            {
                a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
            }

            string mins = Convert.ToString(min);
            string maxs = Convert.ToString(max);
            if (digits > 0)
            {
                mins = prefix.Substring(mins.Length) + mins;
                maxs = prefix.Substring(maxs.Length) + maxs;
            }

            AssertTrue(Operations.Run(a, mins));
            AssertTrue(Operations.Run(a, maxs));
            for (int iter2 = 0; iter2 < 100; iter2++)
            {
                int x = Random().NextInt(2 * max);
                bool expected = x >= min && x <= max;
                string sx = Convert.ToString(x);
                if (sx.Length < digits)
                {
                    // Left-fill with 0s
                    sx = b.ToString().Substring(sx.Length) + sx;
                }
                else if (digits == 0)
                {
                    // Left-fill with random number of 0s:
                    int numZeros = Random().NextInt(10);
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < numZeros; i++)
                    {
                        sb.Append('0');
                    }

                    sb.Append(sx);
                    sx = sb.ToString();
                }

                AssertEquals(expected, Operations.Run(a, sx));
            }
        }
    }

    private void AssertMatches(Lucene.Util.Automaton.Automaton a, params string[] strings)
    {
        HashSet<IntsRef> expected = new HashSet<IntsRef>();
        foreach (string s in strings)
        {
            IntsRefBuilder ints = new IntsRefBuilder();
            expected.Add(Fst.Util.ToUTF32(CharBuffer.Wrap(s), ints));
        }

        AssertEquals(expected, TestOperations.GetFiniteStrings(a));
    }

    public virtual void TestConcatenatePreservesDet()
    {
        Lucene.Util.Automaton.Automaton a1 = Automata.MakeString("foobar");
        AutomatonTestUtil.AssertMinimalDFA(a1);
        Lucene.Util.Automaton.Automaton a2 = Automata.MakeString("baz");
        AutomatonTestUtil.AssertMinimalDFA(a2);
        Lucene.Util.Automaton.Automaton a3 = Operations.Concatenate(DummyArrays.AsList(a1, a2));
        AutomatonTestUtil.AssertMinimalDFA(a3);
    }

    public virtual void TestRemoveDeadStates()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s1 = a.CreateState();
        // create dead state
        a.CreateState();
        a.SetAccept(s1, true);
        a.FinishState();
        AssertEquals(2, a.GetNumStates());
        a = Operations.RemoveDeadStates(a);
        AssertEquals(1, a.GetNumStates());
    }

    public virtual void TestRemoveDeadStatesEmpty1()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.FinishState();
        AssertTrue(Operations.IsEmpty(a));
        AssertTrue(Operations.IsEmpty(Operations.RemoveDeadStates(a)));
    }

    public virtual void TestRemoveDeadStatesEmpty2()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.FinishState();
        AssertTrue(Operations.IsEmpty(a));
        AssertTrue(Operations.IsEmpty(Operations.RemoveDeadStates(a)));
    }

    public virtual void TestRemoveDeadStatesEmpty3()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int fini = a.CreateState();
        a.AddTransition(init, fini, 'a');
        Lucene.Util.Automaton.Automaton a2 = Operations.RemoveDeadStates(a);
        AssertEquals(0, a2.GetNumStates());
    }

    public virtual void TestConcatEmpty()
    {
        // If you concat empty automaton to anything the result should still be empty:
        Lucene.Util.Automaton.Automaton a = Operations.Concatenate(ListUtils.Of(Automata.MakeEmpty(), Automata.MakeString("foo")));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertEquals(new HashSet<IntsRef>(), TestOperations.GetFiniteStrings(a));
        a = Operations.Concatenate(ListUtils.Of(Automata.MakeString("foo"), Automata.MakeEmpty()));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertEquals(new HashSet<IntsRef>(), TestOperations.GetFiniteStrings(a));
    }

    public virtual void TestSeemsNonEmptyButIsNot1()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        // Init state has a transition but doesn't lead to accept
        int init = a.CreateState();
        int s = a.CreateState();
        a.AddTransition(init, s, 'a');
        a.FinishState();
        AssertTrue(Operations.IsEmpty(a));
    }

    public virtual void TestSeemsNonEmptyButIsNot2()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int init = a.CreateState();
        int s = a.CreateState();
        a.AddTransition(init, s, 'a');
        // An orphan'd accept state
        s = a.CreateState();
        a.SetAccept(s, true);
        a.FinishState();
        AssertTrue(Operations.IsEmpty(a));
    }

    public virtual void TestSameLanguage1()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeEmptyString();
        Lucene.Util.Automaton.Automaton a2 = Automata.MakeEmptyString();
        int state = a2.CreateState();
        a2.AddTransition(0, state, 'a');
        a2.FinishState();
        AssertTrue(AutomatonTestUtil.SameLanguage(a, Operations.RemoveDeadStates(a2)));
    }

    private Lucene.Util.Automaton.Automaton RandomNoOp(Lucene.Util.Automaton.Automaton a)
    {
        switch (Random().NextInt(7))
        {
            case 0:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: determinize");
                }

                return Operations.Determinize(a, int.MaxValue);
            case 1:
                if (a.GetNumStates() < 100)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  randomNoOp: minimize");
                    }

                    return MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
                }
                else
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  randomNoOp: skip op=minimize: too many states (" + a.GetNumStates() + ")");
                    }

                    return a;
                }

            case 2:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: removeDeadStates");
                }

                return Operations.RemoveDeadStates(a);
            case 3:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: reverse reverse");
                }

                a = Operations.Reverse(a);
                a = RandomNoOp(a);
                return Operations.Reverse(a);
            case 4:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: concat empty string");
                }

                return Operations.Concatenate(ListUtils.Of(a, Automata.MakeEmptyString()));
            case 5:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: union empty automaton");
                }

                return Operations.Union(ListUtils.Of(a, Automata.MakeEmpty()));
            case 6:
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  randomNoOp: do nothing!");
                }

                return a;
        }

        if (Asserts.Enabled && !(false))
            throw new InvalidOperationException("false");
        return null;
    }

    private static bool HasMassiveTerm(ICollection<BytesRef> terms)
    {
        foreach (BytesRef term in terms)
        {
            if (term.length > Automata.MAX_STRING_UNION_TERM_LENGTH)
            {
                return true;
            }
        }

        return false;
    }

    private Lucene.Util.Automaton.Automaton UnionTerms(ICollection<BytesRef> terms)
    {
        Lucene.Util.Automaton.Automaton a;
        if (Random().NextBoolean() || HasMassiveTerm(terms))
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: unionTerms: use union");
            }

            IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
            foreach (BytesRef term in terms)
            {
                @as.Add(Automata.MakeString(term.Utf8ToString()));
            }

            a = Operations.Union(@as);
        }
        else
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: unionTerms: use makeStringUnion");
            }

            IList<BytesRef> termsList = new List<BytesRef>(terms);
            Collections.Sort(termsList);
            a = Automata.MakeStringUnion(termsList);
        }

        return RandomNoOp(a);
    }

    private string GetRandomString()
    {
        // return TestUtil.randomSimpleString(random());
        return TestUtil.RandomRealisticUnicodeString(Random());
    }

    public virtual void TestRandomFinite()
    {
        int numTerms = AtLeast(10);
        int iters = AtLeast(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numTerms=" + numTerms + " iters=" + iters);
        }

        HashSet<BytesRef> terms = new HashSet<BytesRef>();
        while (terms.Count < numTerms)
        {
            terms.Add(NewBytesRef(GetRandomString()));
        }

        Lucene.Util.Automaton.Automaton a = UnionTerms(terms);
        AssertSame(terms, a);
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + iter + " numTerms=" + terms.Count + " a.numStates=" + a.GetNumStates());
            }

            switch (Random().NextInt(15))
            {
                case 0:
                    // concatenate prefix
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=concat prefix");
                        }

                        HashSet<BytesRef> newTerms = new HashSet<BytesRef>();
                        BytesRef prefix = NewBytesRef(GetRandomString());
                        BytesRefBuilder newTerm = new BytesRefBuilder();
                        foreach (BytesRef term in terms)
                        {
                            newTerm.CopyBytes(prefix);
                            newTerm.Append(term);
                            newTerms.Add(newTerm.ToBytesRef());
                        }

                        terms = newTerms;
                        bool wasDeterministic = a.IsDeterministic();
                        a = Operations.Concatenate(ListUtils.Of(Automata.MakeString(prefix.Utf8ToString()), a));
                        if (wasDeterministic)
                        {
                            AssertEquals(wasDeterministic, a.IsDeterministic());
                        }
                    }

                    break;
                case 1:
                    // concatenate suffix
                    {
                        BytesRef suffix = NewBytesRef(GetRandomString());
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=concat suffix " + suffix);
                        }

                        HashSet<BytesRef> newTerms = new HashSet<BytesRef>();
                        BytesRefBuilder newTerm = new BytesRefBuilder();
                        foreach (BytesRef term in terms)
                        {
                            newTerm.CopyBytes(term);
                            newTerm.Append(suffix);
                            newTerms.Add(newTerm.ToBytesRef());
                        }

                        terms = newTerms;
                        a = Operations.Concatenate(ListUtils.Of(a, Automata.MakeString(suffix.Utf8ToString())));
                    }

                    break;
                case 2:
                    // determinize
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  op=determinize");
                    }

                    a = Operations.Determinize(a, int.MaxValue);
                    AssertTrue(a.IsDeterministic());
                    break;
                case 3:
                    if (a.GetNumStates() < 100)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=minimize");
                        }

                        // minimize
                        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
                    }
                    else if (VERBOSE)
                    {
                        DummySystem.@out.Println("  skip op=minimize: too many states (" + a.GetNumStates() + ")");
                    }

                    break;
                case 4:
                    // union
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=union");
                        }

                        HashSet<BytesRef> newTerms = new HashSet<BytesRef>();
                        int numNewTerms = Random().NextInt(5);
                        while (newTerms.Count < numNewTerms)
                        {
                            newTerms.Add(NewBytesRef(GetRandomString()));
                        }

                        terms.AddAll(newTerms);
                        Lucene.Util.Automaton.Automaton newA = UnionTerms(newTerms);
                        a = Operations.Union(ListUtils.Of(a, newA));
                    }

                    break;
                case 5:
                    // optional
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=optional");
                        }

                        // NOTE: This can add a dead state:
                        a = Operations.Optional(a);
                        terms.Add(NewBytesRef());
                    }

                    break;
                case 6:
                    // minus finite
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=minus finite");
                        }

                        if (terms.Count > 0)
                        {
                            RandomAcceptedStrings rasl = new RandomAcceptedStrings(Operations.RemoveDeadStates(a));
                            HashSet<BytesRef> toRemove = new HashSet<BytesRef>();
                            int numToRemove = TestUtil.NextInt(Random(), 1, (terms.Count + 1) / 2);
                            while (toRemove.Count < numToRemove)
                            {
                                int[] ints = rasl.GetRandomAcceptedString(Random());
                                BytesRef term = NewBytesRef(UnicodeUtil.NewString(ints, 0, ints.Length));
                                if (toRemove.Contains(term) == false)
                                {
                                    toRemove.Add(term);
                                }
                            }

                            foreach (BytesRef term in toRemove)
                            {
                                bool removed = terms.Remove(term);
                                AssertTrue(removed);
                            }

                            Lucene.Util.Automaton.Automaton a2 = UnionTerms(toRemove);
                            a = AutomatonTestUtil.Minus(a, a2, int.MaxValue);
                        }
                    }

                    break;
                case 7:
                    {
                        // minus infinite
                        IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
                        int count = TestUtil.NextInt(Random(), 1, 5);
                        HashSet<int> prefixes = new HashSet<int>();
                        while (prefixes.Count < count)
                        {
                            // prefix is a leading ascii byte; we remove <prefix>* from a
                            int prefix = Random().NextInt(128);
                            prefixes.Add(prefix);
                        }

                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=minus infinite prefixes=" + prefixes);
                        }

                        foreach (int prefix in prefixes)
                        {
                            // prefix is a leading ascii byte; we remove <prefix>* from a
                            Lucene.Util.Automaton.Automaton suba2 = new Lucene.Util.Automaton.Automaton();
                            int init = suba2.CreateState();
                            int state = suba2.CreateState();
                            suba2.AddTransition(init, state, prefix);
                            suba2.SetAccept(state, true);
                            suba2.AddTransition(state, state, Character.MinCodePoint, Character.MaxCodePoint);
                            suba2.FinishState();
                            @as.Add(suba2);
                            IEnumerator<BytesRef> it = terms.GetEnumerator();
                            List<BytesRef> toRemove = new List<BytesRef>();
                            while (it.MoveNext())
                            {
                                BytesRef term = it.Current;
                                if (term.length > 0 && (term.bytes[term.offset] & 0xFF) == prefix)
                                {
                                    //it.Remove();
                                    toRemove.Add(term);
                                }
                            }
                            foreach (var term in toRemove)
                            {
                                terms.Remove(term);
                            }
                        }

                        Lucene.Util.Automaton.Automaton a2 = RandomNoOp(Operations.Union(@as));
                        a = AutomatonTestUtil.Minus(a, a2, DEFAULT_DETERMINIZE_WORK_LIMIT);
                    }

                    break;
                case 8:
                    {
                        int count = TestUtil.NextInt(Random(), 10, 20);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=intersect infinite count=" + count);
                        }

                        // intersect infinite
                        IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
                        HashSet<int> prefixes = new HashSet<int>();
                        while (prefixes.Count < count)
                        {
                            int prefix = Random().NextInt(128);
                            prefixes.Add(prefix);
                        }

                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  prefixes=" + prefixes);
                        }

                        foreach (int prefix in prefixes.Stream().MapToInt(v => v).ToArray())
                        {
                            // prefix is a leading ascii byte; we retain <prefix>* in a
                            Lucene.Util.Automaton.Automaton suba2 = new Lucene.Util.Automaton.Automaton();
                            int init = suba2.CreateState();
                            int state = suba2.CreateState();
                            suba2.AddTransition(init, state, prefix);
                            suba2.SetAccept(state, true);
                            suba2.AddTransition(state, state, Character.MinCodePoint, Character.MaxCodePoint);
                            suba2.FinishState();
                            @as.Add(suba2);
                            prefixes.Add(prefix);
                        }

                        Lucene.Util.Automaton.Automaton a2 = Operations.Union(@as);
                        if (Random().NextBoolean())
                        {
                            a2 = Operations.Determinize(a2, DEFAULT_DETERMINIZE_WORK_LIMIT);
                        }
                        else if (Random().NextBoolean())
                        {
                            a2 = MinimizationOperations.Minimize(a2, DEFAULT_DETERMINIZE_WORK_LIMIT);
                        }

                        a = Operations.Intersection(a, a2);
                        IEnumerator<BytesRef> it = terms.GetEnumerator();
                        List<BytesRef> toRemove = new List<BytesRef>();
                        while (it.MoveNext())
                        {
                            BytesRef term = it.Current;
                            if (term.length == 0 || prefixes.Contains(term.bytes[term.offset] & 0xff) == false)
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("  drop term=" + term);
                                }
                                toRemove.Add(it.Current);
                            }
                            else
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("  keep term=" + term);
                                }
                            }
                        }
                        foreach (var item in toRemove)
                        {
                            terms.Remove(item);
                        }
                    }

                    break;
                case 9:
                    // reverse
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=reverse");
                        }

                        a = Operations.Reverse(a);
                        HashSet<BytesRef> newTerms = new HashSet<BytesRef>();
                        foreach (BytesRef term in terms)
                        {
                            newTerms.Add(NewBytesRef(new StringBuilder(term.Utf8ToString()).Reverse().ToString()));
                        }

                        terms = newTerms;
                    }

                    break;
                case 10:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  op=randomNoOp");
                    }

                    a = RandomNoOp(a);
                    break;
                case 11:
                    // interval
                    {
                        int min = Random().NextInt(1000);
                        int max = min + Random().NextInt(50);
                        // digits must be non-zero else we make cycle
                        int digits = Convert.ToString(max).Length;
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=union interval min=" + min + " max=" + max + " digits=" + digits);
                        }

                        a = Operations.Union(ListUtils.Of(a, Automata.MakeDecimalInterval(min, max, digits)));
                        StringBuilder b = new StringBuilder();
                        for (int i = 0; i < digits; i++)
                        {
                            b.Append('0');
                        }

                        string prefix = b.ToString();
                        for (int i = min; i <= max; i++)
                        {
                            string s = Convert.ToString(i);
                            if (s.Length < digits)
                            {
                                // Left-fill with 0s
                                s = prefix.Substring(s.Length) + s;
                            }

                            terms.Add(NewBytesRef(s));
                        }
                    }

                    break;
                case 12:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  op=remove the empty string");
                    }

                    a = AutomatonTestUtil.Minus(a, Automata.MakeEmptyString(), DEFAULT_DETERMINIZE_WORK_LIMIT);
                    terms.Remove(NewBytesRef());
                    break;
                case 13:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  op=add the empty string");
                    }

                    a = Operations.Union(ListUtils.Of(a, Automata.MakeEmptyString()));
                    terms.Add(NewBytesRef());
                    break;
                case 14:
                    // Safety in case we are really unlucky w/ the dice:
                    if (terms.Count <= numTerms * 3)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  op=concat finite automaton");
                        }

                        int count = Random().NextBoolean() ? 2 : 3;
                        HashSet<BytesRef> addTerms = new HashSet<BytesRef>();
                        while (addTerms.Count < count)
                        {
                            addTerms.Add(NewBytesRef(GetRandomString()));
                        }

                        if (VERBOSE)
                        {
                            foreach (BytesRef term in addTerms)
                            {
                                DummySystem.@out.Println("    term=" + term);
                            }
                        }

                        Lucene.Util.Automaton.Automaton a2 = UnionTerms(addTerms);
                        HashSet<BytesRef> newTerms = new HashSet<BytesRef>();
                        if (Random().NextBoolean())
                        {
                            // suffix
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("  do suffix");
                            }

                            a = Operations.Concatenate(ListUtils.Of(a, RandomNoOp(a2)));
                            BytesRefBuilder newTerm = new BytesRefBuilder();
                            foreach (BytesRef term in terms)
                            {
                                foreach (BytesRef suffix in addTerms)
                                {
                                    newTerm.CopyBytes(term);
                                    newTerm.Append(suffix);
                                    newTerms.Add(newTerm.ToBytesRef());
                                }
                            }
                        }
                        else
                        {
                            // prefix
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("  do prefix");
                            }

                            a = Operations.Concatenate(ListUtils.Of(RandomNoOp(a2), a));
                            BytesRefBuilder newTerm = new BytesRefBuilder();
                            foreach (BytesRef term in terms)
                            {
                                foreach (BytesRef prefix in addTerms)
                                {
                                    newTerm.CopyBytes(prefix);
                                    newTerm.Append(term);
                                    newTerms.Add(newTerm.ToBytesRef());
                                }
                            }
                        }

                        terms = newTerms;
                    }

                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }

            AssertSame(terms, a);
            AssertEquals(AutomatonTestUtil.IsDeterministicSlow(a), a.IsDeterministic());
            if (Random().NextInt(10) == 7)
            {
                a = VerifyTopoSort(a);
            }
        }

        AssertSame(terms, a);
    }

    /// <summary>
    /// Runs topo sort, verifies transitions then only "go forwards", and builds and returns new
    /// automaton with those remapped toposorted states.
    /// </summary>
    private Lucene.Util.Automaton.Automaton VerifyTopoSort(Lucene.Util.Automaton.Automaton a)
    {
        int[] sorted = Operations.TopoSortStates(a);
        // This can be < if we removed dead states:
        AssertTrue(sorted.Length <= a.GetNumStates());
        Lucene.Util.Automaton.Automaton a2 = new Lucene.Util.Automaton.Automaton();
        int[] stateMap = new int[a.GetNumStates()];
        DummyArrays.Fill(stateMap, -1);
        Transition transition = new Transition();
        foreach (int state in sorted)
        {
            int newState = a2.CreateState();
            a2.SetAccept(newState, a.IsAccept(state));
            // Each state should only appear once in the sort:
            AssertEquals(-1, stateMap[state]);
            stateMap[state] = newState;
        }

        // 2nd pass: add new transitions
        foreach (int state in sorted)
        {
            int count = a.InitTransition(state, transition);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(transition);
                if (Asserts.Enabled && !(stateMap[transition.dest] > stateMap[state]))
                    throw new InvalidOperationException("stateMap[transition.dest]>stateMap[state]");
                a2.AddTransition(stateMap[state], stateMap[transition.dest], transition.min, transition.max);
            }
        }

        a2.FinishState();
        return a2;
    }

    private void AssertSame(ICollection<BytesRef> terms, Lucene.Util.Automaton.Automaton a)
    {
        try
        {
            AssertTrue(AutomatonTestUtil.IsFinite(a));
            AssertFalse(Operations.IsTotal(a));
            Lucene.Util.Automaton.Automaton detA = Operations.Determinize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
            // Make sure all terms are accepted:
            IntsRefBuilder scratch = new IntsRefBuilder();
            foreach (BytesRef term in terms)
            {
                Fst.Util.ToIntsRef(term, scratch);
                AssertTrue("failed to accept term=" + term.Utf8ToString(), Operations.Run(detA, term.Utf8ToString()));
            }

            // Use getFiniteStrings:
            HashSet<IntsRef> expected = new HashSet<IntsRef>();
            foreach (BytesRef term in terms)
            {
                IntsRefBuilder intsRef = new IntsRefBuilder();
                Fst.Util.ToUTF32(CharBuffer.Wrap(term.Utf8ToString()), intsRef);
                expected.Add(intsRef.ToIntsRef());
            }

            HashSet<IntsRef> actual = TestOperations.GetFiniteStrings(a);
            if (expected.SetEquals(actual) == false)
            {
                DummySystem.@out.Println("FAILED:");
                foreach (IntsRef term in expected)
                {
                    if (actual.Contains(term) == false)
                    {
                        DummySystem.@out.Println("  term=" + term + " should be accepted but isn't");
                    }
                }

                foreach (IntsRef term in actual)
                {
                    if (expected.Contains(term) == false)
                    {
                        DummySystem.@out.Println("  term=" + term + " is accepted but should not be");
                    }
                }

                throw new InvalidOperationException("mismatch");
            }

            // Use sameLanguage:
            Lucene.Util.Automaton.Automaton a2 = Operations.RemoveDeadStates(Operations.Determinize(UnionTerms(terms), int.MaxValue));
            AssertTrue(AutomatonTestUtil.SameLanguage(a2, Operations.RemoveDeadStates(Operations.Determinize(a, int.MaxValue))));
            // Do same check, in UTF8 space
            Lucene.Util.Automaton.Automaton utf8 = RandomNoOp(new UTF32ToUTF8().Convert(a));
            HashSet<IntsRef> expected2 = new HashSet<IntsRef>();
            foreach (BytesRef term in terms)
            {
                IntsRefBuilder intsRef = new IntsRefBuilder();
                Fst.Util.ToIntsRef(term, intsRef);
                expected2.Add(intsRef.ToIntsRef());
            }

            AssertEquals(expected2, TestOperations.GetFiniteStrings(utf8));
        }
        catch (InvalidOperationException ae)
        {
            DummySystem.@out.Println("TEST: FAILED: not same");
            DummySystem.@out.Println("  terms (count=" + terms.Count + "):");
            foreach (BytesRef term in terms)
            {
                DummySystem.@out.Println("    " + term);
            }

            DummySystem.@out.Println("  automaton:");
            DummySystem.@out.Println(a.ToDot());
            // a.writeDot("fail");
            throw;
        }
    }

    private bool Accepts(Lucene.Util.Automaton.Automaton a, BytesRef b)
    {
        IntsRefBuilder intsBuilder = new IntsRefBuilder();
        Fst.Util.ToIntsRef(b, intsBuilder);
        return Operations.Run(a, intsBuilder.ToIntsRef());
    }

    private Lucene.Util.Automaton.Automaton MakeBinaryInterval(BytesRef minTerm, bool minInclusive, BytesRef maxTerm, bool maxInclusive)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: minTerm=" + minTerm + " minInclusive=" + minInclusive + " maxTerm=" + maxTerm + " maxInclusive=" + maxInclusive);
        }

        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(minTerm, minInclusive, maxTerm, maxInclusive);
        Lucene.Util.Automaton.Automaton minA = MinimizationOperations.Minimize(a, int.MaxValue);
        if (minA.GetNumStates() != a.GetNumStates())
        {
            AssertTrue(minA.GetNumStates() < a.GetNumStates());
            DummySystem.@out.Println("Original was not minimal:");
            DummySystem.@out.Println("Original:\n" + a.ToDot());
            DummySystem.@out.Println("Minimized:\n" + minA.ToDot());
            DummySystem.@out.Println("minTerm=" + minTerm + " minInclusive=" + minInclusive);
            DummySystem.@out.Println("maxTerm=" + maxTerm + " maxInclusive=" + maxInclusive);
            Fail("automaton was not minimal");
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println(a.ToDot());
        }

        return a;
    }

    public virtual void TestMakeBinaryIntervalFiniteCasesBasic()
    {
        // 0 (incl) - 00 (incl)
        byte[] zeros = new byte[3];
        Lucene.Util.Automaton.Automaton a = MakeBinaryInterval(NewBytesRef(zeros, 0, 1), true, NewBytesRef(zeros, 0, 2), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertFalse(Accepts(a, NewBytesRef()));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 1)));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 2)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 3)));
        // '' (incl) - 00 (incl)
        a = MakeBinaryInterval(NewBytesRef(), true, NewBytesRef(zeros, 0, 2), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertTrue(Accepts(a, NewBytesRef()));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 1)));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 2)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 3)));
        // '' (excl) - 00 (incl)
        a = MakeBinaryInterval(NewBytesRef(), false, NewBytesRef(zeros, 0, 2), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertFalse(Accepts(a, NewBytesRef()));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 1)));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 2)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 3)));
        // 0 (excl) - 00 (incl)
        a = MakeBinaryInterval(NewBytesRef(zeros, 0, 1), false, NewBytesRef(zeros, 0, 2), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertFalse(Accepts(a, NewBytesRef()));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 1)));
        AssertTrue(Accepts(a, NewBytesRef(zeros, 0, 2)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 3)));
        // 0 (excl) - 00 (excl)
        a = MakeBinaryInterval(NewBytesRef(zeros, 0, 1), false, NewBytesRef(zeros, 0, 2), false);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertFalse(Accepts(a, NewBytesRef()));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 1)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 2)));
        AssertFalse(Accepts(a, NewBytesRef(zeros, 0, 3)));
    }

    public virtual void TestMakeBinaryIntervalFiniteCasesRandom()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            BytesRef prefix = NewBytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
            BytesRefBuilder b = new BytesRefBuilder();
            b.Append(prefix);
            int numZeros = Random().NextInt(10);
            for (int i = 0; i < numZeros; i++)
            {
                b.Append((byte)(0));
            }

            BytesRef minTerm = b.Get();
            b = new BytesRefBuilder();
            b.Append(minTerm);
            numZeros = Random().NextInt(10);
            for (int i = 0; i < numZeros; i++)
            {
                b.Append((byte)(0));
            }

            BytesRef maxTerm = b.Get();
            bool minInclusive = Random().NextBoolean();
            bool maxInclusive = Random().NextBoolean();
            Lucene.Util.Automaton.Automaton a = MakeBinaryInterval(minTerm, minInclusive, maxTerm, maxInclusive);
            AssertTrue(AutomatonTestUtil.IsFinite(a));
            int expectedCount = maxTerm.length - minTerm.length + 1;
            if (minInclusive == false)
            {
                expectedCount--;
            }

            if (maxInclusive == false)
            {
                expectedCount--;
            }

            if (expectedCount <= 0)
            {
                AssertTrue(Operations.IsEmpty(a));
                continue;
            }
            else
            {
                // Enumerate all finite strings and verify the count matches what we expect:
                AssertEquals(expectedCount, TestOperations.GetFiniteStrings(a, expectedCount).Count);
            }

            b = new BytesRefBuilder();
            b.Append(minTerm);
            if (minInclusive == false)
            {
                AssertFalse(Accepts(a, b.Get()));
                b.Append((byte)(0));
            }

            while (b.Length() < maxTerm.length)
            {
                b.Append((byte)(0));
                bool expected;
                if (b.Length() == maxTerm.length)
                {
                    expected = maxInclusive;
                }
                else
                {
                    expected = true;
                }

                AssertEquals(expected, Accepts(a, b.Get()));
            }
        }
    }

    public virtual void TestMakeBinaryIntervalRandom()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            BytesRef minTerm = TestUtil.RandomBinaryTerm(Random());
            bool minInclusive = Random().NextBoolean();
            BytesRef maxTerm = TestUtil.RandomBinaryTerm(Random());
            bool maxInclusive = Random().NextBoolean();
            Lucene.Util.Automaton.Automaton a = MakeBinaryInterval(minTerm, minInclusive, maxTerm, maxInclusive);
            for (int iter2 = 0; iter2 < 500; iter2++)
            {
                BytesRef term = TestUtil.RandomBinaryTerm(Random());
                int minCmp = minTerm.CompareTo(term);
                int maxCmp = maxTerm.CompareTo(term);
                bool expected;
                if (minCmp > 0 || maxCmp < 0)
                {
                    expected = false;
                }
                else if (minCmp == 0 && maxCmp == 0)
                {
                    expected = minInclusive && maxInclusive;
                }
                else if (minCmp == 0)
                {
                    expected = minInclusive;
                }
                else if (maxCmp == 0)
                {
                    expected = maxInclusive;
                }
                else
                {
                    expected = true;
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("  check term=" + term + " expected=" + expected);
                }

                IntsRefBuilder intsBuilder = new IntsRefBuilder();
                Fst.Util.ToIntsRef(term, intsBuilder);
                AssertEquals(expected, Operations.Run(a, intsBuilder.ToIntsRef()));
            }
        }
    }

    private static IntsRef IntsRef(string s)
    {
        IntsRefBuilder intsBuilder = new IntsRefBuilder();
        Fst.Util.ToIntsRef(NewBytesRef(s), intsBuilder);
        return intsBuilder.ToIntsRef();
    }

    public virtual void TestMakeBinaryIntervalBasic()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef("bar"), true, NewBytesRef("foo"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertTrue(Operations.Run(a, IntsRef("foo")));
        AssertTrue(Operations.Run(a, IntsRef("beep")));
        AssertFalse(Operations.Run(a, IntsRef("baq")));
        AssertTrue(Operations.Run(a, IntsRef("bara")));
    }

    public virtual void TestMakeBinaryIntervalLowerBoundEmptyString()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef(""), true, NewBytesRef("bar"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertFalse(Operations.Run(a, IntsRef("bara")));
        AssertFalse(Operations.Run(a, IntsRef("baz")));
        a = Automata.MakeBinaryInterval(NewBytesRef(""), false, NewBytesRef("bar"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertFalse(Operations.Run(a, IntsRef("bara")));
        AssertFalse(Operations.Run(a, IntsRef("baz")));
    }

    public virtual void TestMakeBinaryIntervalEqual()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef("bar"), true, NewBytesRef("bar"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertTrue(AutomatonTestUtil.IsFinite(a));
        AssertEquals(1, TestOperations.GetFiniteStrings(a).Count);
    }

    public virtual void TestMakeBinaryIntervalCommonPrefix()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef("bar"), true, NewBytesRef("barfoo"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("bam")));
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertTrue(Operations.Run(a, IntsRef("bara")));
        AssertTrue(Operations.Run(a, IntsRef("barf")));
        AssertTrue(Operations.Run(a, IntsRef("barfo")));
        AssertTrue(Operations.Run(a, IntsRef("barfoo")));
        AssertTrue(Operations.Run(a, IntsRef("barfonz")));
        AssertFalse(Operations.Run(a, IntsRef("barfop")));
        AssertFalse(Operations.Run(a, IntsRef("barfoop")));
    }

    public virtual void TestMakeBinaryExceptEmpty()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeNonEmptyBinary();
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef(TestUtil.RandomRealisticUnicodeString(Random(), 1, 10))));
    }

    public virtual void TestMakeBinaryIntervalOpenMax()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef("bar"), true, null, true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("bam")));
        AssertTrue(Operations.Run(a, IntsRef("bar")));
        AssertTrue(Operations.Run(a, IntsRef("bara")));
        AssertTrue(Operations.Run(a, IntsRef("barf")));
        AssertTrue(Operations.Run(a, IntsRef("barfo")));
        AssertTrue(Operations.Run(a, IntsRef("barfoo")));
        AssertTrue(Operations.Run(a, IntsRef("barfonz")));
        AssertTrue(Operations.Run(a, IntsRef("barfop")));
        AssertTrue(Operations.Run(a, IntsRef("barfoop")));
        AssertTrue(Operations.Run(a, IntsRef("zzz")));
    }

    public virtual void TestMakeBinaryIntervalOpenMaxZeroLengthMin()
    {
        // when including min, automaton should accept "a"
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef(""), true, null, true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("aaaaaa")));
        // excluding min should still accept "a"
        a = Automata.MakeBinaryInterval(NewBytesRef(""), false, null, true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("aaaaaa")));
    }

    public virtual void TestMakeBinaryIntervalOpenMin()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(null, true, NewBytesRef("foo"), true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertFalse(Operations.Run(a, IntsRef("foz")));
        AssertFalse(Operations.Run(a, IntsRef("zzz")));
        AssertTrue(Operations.Run(a, IntsRef("foo")));
        AssertTrue(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("aaa")));
        AssertTrue(Operations.Run(a, IntsRef("bz")));
    }

    public virtual void TestMakeBinaryIntervalOpenBoth()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(null, true, null, true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(Operations.Run(a, IntsRef("foz")));
        AssertTrue(Operations.Run(a, IntsRef("zzz")));
        AssertTrue(Operations.Run(a, IntsRef("foo")));
        AssertTrue(Operations.Run(a, IntsRef("")));
        AssertTrue(Operations.Run(a, IntsRef("a")));
        AssertTrue(Operations.Run(a, IntsRef("aaa")));
        AssertTrue(Operations.Run(a, IntsRef("bz")));
    }

    public virtual void TestAcceptAllEmptyStringMin()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryInterval(NewBytesRef(), true, null, true);
        AutomatonTestUtil.AssertMinimalDFA(a);
        AssertTrue(AutomatonTestUtil.SameLanguage(Automata.MakeAnyBinary(), a));
    }

    private static IntsRef ToIntsRef(string s)
    {
        IntsRefBuilder b = new IntsRefBuilder();
        for (int i = 0, cp = 0; i < s.Length; i += Character.CharCount(cp))
        {
            cp = s.CodePointAt(i);
            b.Append(cp);
        }

        return b.Get();
    }

    public virtual void TestGetSingleton()
    {
        int iters = AtLeast(10000);
        for (int iter = 0; iter < iters; iter++)
        {
            string s = TestUtil.RandomRealisticUnicodeString(Random());
            Lucene.Util.Automaton.Automaton a = Automata.MakeString(s);
            AssertEquals(ToIntsRef(s), Operations.GetSingleton(a));
        }
    }

    public virtual void TestGetSingletonEmptyString()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s = a.CreateState();
        a.SetAccept(s, true);
        a.FinishState();
        AssertEquals(new IntsRef(), Operations.GetSingleton(a));
    }

    public virtual void TestGetSingletonNothing()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        a.CreateState();
        a.FinishState();
        AssertNull(Operations.GetSingleton(a));
    }

    public virtual void TestGetSingletonTwo()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int s = a.CreateState();
        int x = a.CreateState();
        a.SetAccept(x, true);
        a.AddTransition(s, x, 55);
        int y = a.CreateState();
        a.SetAccept(y, true);
        a.AddTransition(s, y, 58);
        a.FinishState();
        AssertNull(Operations.GetSingleton(a));
    }

    // LUCENE-9981
    public virtual void TestDeterminizeTooMuchEffort()
    {
        // make sure determinize properly aborts, relatively quickly, for this regexp:
        ExpectThrows<TooComplexToDeterminizeException>(typeof(TooComplexToDeterminizeException), (() =>
        {
            Lucene.Util.Automaton.Automaton a = new RegExp("(.*a){2000}").ToAutomaton();
            Operations.Determinize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        }));
        // ... and for its reversed form too:
        ExpectThrows<TooComplexToDeterminizeException>(typeof(TooComplexToDeterminizeException), (() =>
        {
            Lucene.Util.Automaton.Automaton a = new RegExp("(.*a){2000}").ToAutomaton();
            a = Operations.Reverse(a);
            Operations.Determinize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        }));
    }

    public virtual void TestMakeCharSetEmpty()
    {
        Lucene.Util.Automaton.Automaton expected = Automata.MakeEmpty();
        Lucene.Util.Automaton.Automaton actual = Automata.MakeCharSet(new int[] { });
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMakeCharSetOne()
    {
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('a');
        Lucene.Util.Automaton.Automaton actual = Automata.MakeCharSet(new int[] { 'a' });
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMakeCharSetTwo()
    {
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeChar('a'), Automata.MakeChar('A')));
        Lucene.Util.Automaton.Automaton actual = Automata.MakeCharSet(new int[] { 'a', 'A' });
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMakeCharSetDups()
    {
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('a');
        Lucene.Util.Automaton.Automaton actual = Automata.MakeCharSet(new int[] { 'a', 'a', 'a' });
        AutomatonTestUtil.AssertMinimalDFA(actual);
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }

    public virtual void TestMakeCharCaseInsensitive()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeCaseInsensitiveChar('a');
        AssertTrue(Operations.Run(a, "a"));
        AssertTrue(Operations.Run(a, "A"));
        AssertFalse(Operations.Run(a, "b"));
        a = Automata.MakeCaseInsensitiveChar('A');
        AssertTrue(Operations.Run(a, "a"));
        AssertTrue(Operations.Run(a, "A"));
        AssertFalse(Operations.Run(a, "b"));
        a = Automata.MakeCaseInsensitiveChar('Σ');
        AssertTrue(Operations.Run(a, "Σ"));
        AssertTrue(Operations.Run(a, "σ"));
        AssertTrue(Operations.Run(a, "ς"));
        // German sharp S: 'ß' (U+00DF) and 'ẞ' (U+1E9E)
        a = Automata.MakeCaseInsensitiveChar(223);
        AssertTrue(Operations.Run(a, char.ConvertFromUtf32(223)));
        AssertTrue(Operations.Run(a, char.ConvertFromUtf32(7838)));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AutomatonTestUtil.AssertNoDetachedStates(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
    }

    public virtual void TestMakeStringCaseInsensitiveSimple()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeCaseInsensitiveString("abc");
        AssertTrue(Operations.Run(a, "abc"));
        AssertTrue(Operations.Run(a, "AbC"));
        AssertFalse(Operations.Run(a, "ab"));
        AssertFalse(Operations.Run(a, "xyz"));
        a = Automata.MakeCaseInsensitiveString("Σίγμα");
        AssertTrue(Operations.Run(a, "Σίγμα"));
        AssertTrue(Operations.Run(a, "σίγμα"));
        AssertTrue(Operations.Run(a, "ςίγμα"));
        AutomatonTestUtil.AssertMinimalDFA(a);
        AutomatonTestUtil.AssertNoDetachedStates(a);
        AssertTrue(AutomatonTestUtil.IsFinite(a));
    }
}

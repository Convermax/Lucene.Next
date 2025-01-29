using static Lucene.Util.Automaton.Operations;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Fst;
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
using TestUtil = Org.Apache.Lucene.Tests.Util.TestUtil;
using Org.Apache.Lucene.Search;

namespace Lucene.Util.Automaton;
public class TestFiniteStringsIterator : LuceneTestCase
{
    public virtual void TestRandomFiniteStrings1()
    {
        int numStrings = AtLeast(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numStrings=" + numStrings);
        }

        HashSet<IntsRef> strings = new HashSet<IntsRef>();
        IList<Lucene.Util.Automaton.Automaton> automata = new List<Lucene.Util.Automaton.Automaton>();
        IntsRefBuilder scratch = new IntsRefBuilder();
        for (int i = 0; i < numStrings; i++)
        {
            string s = TestUtil.RandomSimpleString(Random(), 1, 200);
            Fst.Util.ToUTF32(s.ToCharArray(), 0, s.Length, scratch);
            if (strings.Add(scratch.ToIntsRef()))
            {
                automata.Add(Automata.MakeString(s));
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  add string=" + s);
                }
            }
        }

        // TODO: we could sometimes use
        // DaciukMihovAutomatonBuilder here
        // TODO: what other random things can we do here...
        Lucene.Util.Automaton.Automaton a = Operations.Union(automata);
        if (Random().NextBoolean())
        {
            a = MinimizationOperations.Minimize(a, 1000000);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: a.minimize numStates=" + a.GetNumStates());
            }
        }
        else if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: a.determinize");
            }

            a = Operations.Determinize(a, 1000000);
        }
        else if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: a.removeDeadStates");
            }

            a = Operations.RemoveDeadStates(a);
        }

        FiniteStringsIterator iterator = new FiniteStringsIterator(a);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertFiniteStringsRecursive(a, actual);
        if (!strings.SetEquals(new HashSet<IntsRef>(actual)))
        {
            DummySystem.@out.Println("strings.size()=" + strings.Count + " actual.size=" + actual.Count);
            IList<IntsRef> x = new List<IntsRef>(strings);
            Collections.Sort(x);
            IList<IntsRef> y = new List<IntsRef>(actual);
            Collections.Sort(y);
            int end = Math.Min(x.Count, y.Count);
            for (int i = 0; i < end; i++)
            {
                DummySystem.@out.Println("  i=" + i + " string=" + ToString(x[i]) + " actual=" + ToString(y[i]));
            }

            Fail("wrong strings found");
        }
    }

    /// <summary>
    /// Basic test for getFiniteStrings
    /// </summary>
    public virtual void TestFiniteStringsBasic()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(List.Of(Automata.MakeString("dog"), Automata.MakeString("duck")));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        FiniteStringsIterator iterator = new FiniteStringsIterator(a);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertFiniteStringsRecursive(a, actual);
        AssertEquals(2, actual.Count);
        IntsRefBuilder dog = new IntsRefBuilder();
        Fst.Util.ToIntsRef(new BytesRef("dog"), dog);
        AssertTrue(actual.Contains(dog.Get()));
        IntsRefBuilder duck = new IntsRefBuilder();
        Fst.Util.ToIntsRef(new BytesRef("duck"), duck);
        AssertTrue(actual.Contains(duck.Get()));
    }

    public virtual void TestFiniteStringsEatsStack()
    {
        char[] chars = new char[50000];
        TestUtil.RandomFixedLengthUnicodeString(Random(), chars, 0, chars.Length);
        string bigString1 = new string (chars);
        TestUtil.RandomFixedLengthUnicodeString(Random(), chars, 0, chars.Length);
        string bigString2 = new string (chars);
        Lucene.Util.Automaton.Automaton a = Operations.Union(List.Of(Automata.MakeString(bigString1), Automata.MakeString(bigString2)));
        FiniteStringsIterator iterator = new FiniteStringsIterator(a);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertEquals(2, actual.Count);
        IntsRefBuilder scratch = new IntsRefBuilder();
        Fst.Util.ToUTF32(bigString1.ToCharArray(), 0, bigString1.Length, scratch);
        AssertTrue(actual.Contains(scratch.Get()));
        Fst.Util.ToUTF32(bigString2.ToCharArray(), 0, bigString2.Length, scratch);
        AssertTrue(actual.Contains(scratch.Get()));
    }

    public virtual void TestWithCycle()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Lucene.Util.Automaton.Automaton a = new RegExp("abc.*", RegExp.NONE).ToAutomaton();
            FiniteStringsIterator iterator = new FiniteStringsIterator(a);
            GetFiniteStrings(iterator);
        }));
    }

    public virtual void TestSingletonNoLimit()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        FiniteStringsIterator iterator = new FiniteStringsIterator(a);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertEquals(1, actual.Count);
        IntsRefBuilder scratch = new IntsRefBuilder();
        Fst.Util.ToUTF32("foobar".ToCharArray(), 0, 6, scratch);
        AssertTrue(actual.Contains(scratch.Get()));
    }

    public virtual void TestShortAccept()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(List.Of(Automata.MakeString("x"), Automata.MakeString("xy")));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        FiniteStringsIterator iterator = new FiniteStringsIterator(a);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertEquals(2, actual.Count);
        IntsRefBuilder x = new IntsRefBuilder();
        Fst.Util.ToIntsRef(new BytesRef("x"), x);
        AssertTrue(actual.Contains(x.Get()));
        IntsRefBuilder xy = new IntsRefBuilder();
        Fst.Util.ToIntsRef(new BytesRef("xy"), xy);
        AssertTrue(actual.Contains(xy.Get()));
    }

    public virtual void TestSingleString()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int start = a.CreateState();
        int end = a.CreateState();
        a.SetAccept(end, true);
        a.AddTransition(start, end, 'a', 'a');
        a.FinishState();
        HashSet<IntsRef> accepted = TestOperations.GetFiniteStrings(a);
        AssertEquals(1, accepted.Count);
        IntsRefBuilder intsRef = new IntsRefBuilder();
        intsRef.Append('a');
        AssertTrue(accepted.Contains(intsRef.ToIntsRef()));
    }

    /// <summary>
    /// All strings generated by the iterator.
    /// </summary>
    internal static IList<IntsRef> GetFiniteStrings(FiniteStringsIterator iterator)
    {
        IList<IntsRef> result = new List<IntsRef>();
        for (IntsRef finiteString; (finiteString = iterator.Next()) != null;)
        {
            result.Add(IntsRef.DeepCopyOf(finiteString));
        }

        return result;
    }

    /// <summary>
    /// Check that strings the automaton returns are as expected.
    /// </summary>
    /// <param name = "automaton">Automaton.</param>
    /// <param name = "actual">Strings generated by automaton.</param>
    private void AssertFiniteStringsRecursive(Lucene.Util.Automaton.Automaton automaton, IList<IntsRef> actual)
    {
        HashSet<IntsRef> expected = AutomatonTestUtil.GetFiniteStringsRecursive(automaton, -1);
        // Check that no string is emitted twice.
        AssertEquals(expected.Count, actual.Count);
        AssertEquals(expected, new HashSet<IntsRef>(actual));
    }

    // ascii only!
    private static string ToString(IntsRef ints)
    {
        BytesRef br = new BytesRef(ints.length);
        for (int i = 0; i < ints.length; i++)
        {
            br.bytes[i] = (byte)(ints.ints[i]);
        }

        br.length = ints.length;
        return br.Utf8ToString();
    }
}
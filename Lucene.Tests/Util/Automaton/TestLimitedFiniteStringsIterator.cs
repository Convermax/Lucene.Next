using static Lucene.Util.Automaton.TestFiniteStringsIterator;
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

namespace Lucene.Util.Automaton;
public class TestLimitedFiniteStringsIterator : LuceneTestCase
{
    public virtual void TestRandomFiniteStrings()
    {
        // Just makes sure we can run on any random finite
        // automaton:
        int iters = AtLeast(100);
        for (int i = 0; i < iters; i++)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            try
            {
                // Must pass a limit because the random automaton
                // can accept MANY strings:
                GetFiniteStrings(new LimitedFiniteStringsIterator(a, Tests.Util.TestUtil.NextInt(Random(), 1, 1000))); // NOTE: cannot do this, because the method is not
            // guaranteed to detect cycles when you have a limit
            // assertTrue(AutomatonTestUtil.isFinite(a));
            }
            catch (ArgumentException _)
            {
                AssertFalse(AutomatonTestUtil.IsFinite(a));
            }
        }
    }

    public virtual void TestInvalidLimitNegative()
    {
        Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new LimitedFiniteStringsIterator(a, -7);
        }));
    }

    public virtual void TestInvalidLimitNull()
    {
        Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new LimitedFiniteStringsIterator(a, 0);
        }));
    }

    public virtual void TestSingleton()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        IList<IntsRef> actual = GetFiniteStrings(new LimitedFiniteStringsIterator(a, 1));
        AssertEquals(1, actual.Count);
        IntsRefBuilder scratch = new IntsRefBuilder();
        Fst.Util.ToUTF32("foobar".ToCharArray(), 0, 6, scratch);
        AssertTrue(actual.Contains(scratch.Get()));
    }

    public virtual void TestLimit()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(ListUtils.Of(Automata.MakeString("foo"), Automata.MakeString("bar")));
        // Test without limit
        FiniteStringsIterator withoutLimit = new LimitedFiniteStringsIterator(a, -1);
        AssertEquals(2, GetFiniteStrings(withoutLimit).Count);
        // Test with limit
        FiniteStringsIterator withLimit = new LimitedFiniteStringsIterator(a, 1);
        AssertEquals(1, GetFiniteStrings(withLimit).Count);
    }

    public virtual void TestSize()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Union(ListUtils.Of(Automata.MakeString("foo"), Automata.MakeString("bar")));
        LimitedFiniteStringsIterator iterator = new LimitedFiniteStringsIterator(a, -1);
        IList<IntsRef> actual = GetFiniteStrings(iterator);
        AssertEquals(2, actual.Count);
        AssertEquals(2, iterator.Size());
    }
}
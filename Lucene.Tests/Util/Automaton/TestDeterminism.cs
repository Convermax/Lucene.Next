using static Lucene.Util.Automaton.Operations;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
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
public class TestDeterminism : LuceneTestCase
{
    /// <summary>
    /// test a bunch of random regular expressions
    /// </summary>
    public virtual void TestRegexps()
    {
        int num = AtLeast(500);
        for (int i = 0; i < num; i++)
        {
            AssertAutomaton(new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE).ToAutomaton());
        }
    }

    /// <summary>
    /// test against a simple, unoptimized det
    /// </summary>
    public virtual void TestAgainstSimple()
    {
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            a = AutomatonTestUtil.DeterminizeSimple(a);
            Lucene.Util.Automaton.Automaton b = Operations.Determinize(a, int.MaxValue);
            // TODO: more verifications possible?
            AssertTrue(AutomatonTestUtil.SameLanguage(a, b));
        }
    }

    private static void AssertAutomaton(Lucene.Util.Automaton.Automaton a)
    {
        a = Operations.Determinize(Operations.RemoveDeadStates(a), DEFAULT_DETERMINIZE_WORK_LIMIT);
        // complement(complement(a)) = a
        Lucene.Util.Automaton.Automaton equivalent = Operations.Complement(Operations.Complement(a, DEFAULT_DETERMINIZE_WORK_LIMIT), DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(AutomatonTestUtil.SameLanguage(a, equivalent));
        // a union a = a
        equivalent = Operations.Determinize(Operations.RemoveDeadStates(Operations.Union(ListUtils.Of(a, a))), DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(AutomatonTestUtil.SameLanguage(a, equivalent));
        // a intersect a = a
        equivalent = Operations.Determinize(Operations.RemoveDeadStates(Operations.Intersection(a, a)), DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(AutomatonTestUtil.SameLanguage(a, equivalent));
        // a minus a = empty
        Lucene.Util.Automaton.Automaton empty = AutomatonTestUtil.Minus(a, a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertTrue(Operations.IsEmpty(empty));
        // as long as don't accept the empty string
        // then optional(a) - empty = a
        if (!Operations.Run(a, ""))
        {
            // System.out.println("test " + a);
            Lucene.Util.Automaton.Automaton optional = Operations.Optional(a);
            // System.out.println("optional " + optional);
            equivalent = AutomatonTestUtil.Minus(optional, Automata.MakeEmptyString(), DEFAULT_DETERMINIZE_WORK_LIMIT);
            // System.out.println("equiv " + equivalent);
            AssertTrue(AutomatonTestUtil.SameLanguage(a, equivalent));
        }
    }
}
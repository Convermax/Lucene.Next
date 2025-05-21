using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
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
public class TestMinimize : LuceneTestCase
{
    /// <summary>
    /// the minimal and non-minimal are compared to ensure they are the same.
    /// </summary>
    public virtual void TestBasic()
    {
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton la = Operations.Determinize(Operations.RemoveDeadStates(a), int.MaxValue);
            Org.Apache.Lucene.Util.Automaton.Automaton lb = MinimizationOperations.Minimize(a, int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(la, lb));
        }
    }

    /// <summary>
    /// compare minimized against minimized with a slower, simple impl. we check not only that they are
    /// the same, but that #states/#transitions are the same.
    /// </summary>
    public virtual void TestAgainstBrzozowski()
    {
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(Random());
            a = AutomatonTestUtil.MinimizeSimple(a);
            Org.Apache.Lucene.Util.Automaton.Automaton b = MinimizationOperations.Minimize(a, int.MaxValue);
            AssertTrue(AutomatonTestUtil.SameLanguage(a, b));
            AssertEquals(a.GetNumStates(), b.GetNumStates());
            int numStates = a.GetNumStates();
            int sum1 = 0;
            for (int s = 0; s < numStates; s++)
            {
                sum1 += a.GetNumTransitions(s);
            }

            int sum2 = 0;
            for (int s = 0; s < numStates; s++)
            {
                sum2 += b.GetNumTransitions(s);
            }

            AssertEquals(sum1, sum2);
        }
    }

    /// <summary>
    /// n^2 space usage in Hopcroft minimization?
    /// </summary>
    public virtual void TestMinimizeHuge()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = new RegExp("+-*(A|.....|BC)*]", RegExp.NONE).ToAutomaton();
        Org.Apache.Lucene.Util.Automaton.Automaton b = MinimizationOperations.Minimize(a, 1000000);
        AssertTrue(b.IsDeterministic());
    }
}
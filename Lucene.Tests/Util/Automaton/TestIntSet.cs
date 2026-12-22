using Lucene.Tests.Util;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Util.Automaton;
public class TestIntSet : LuceneTestCase
{
    public virtual void TestFreezeEqualitySmallSet()
    {
        TestFreezeEquality(10);
    }

    public virtual void TestFreezeEqualityLargeSet()
    {
        TestFreezeEquality(100);
    }

    private void TestFreezeEquality(int size)
    {
        StateSet stateSet = new StateSet(0);
        for (int i = 0; i < size; i++)
        {
            // Some duplicates is nice but not critical
            stateSet.Incr(Random().NextInt(i + 1));
        }

        IntSet frozen0 = stateSet.Freeze(0);
        AssertEquals("Frozen set not equal to origin sorted set.", stateSet, frozen0);
        AssertEquals("Symmetry: Sorted set not equal to frozen set.", frozen0, stateSet);
        IntSet frozen1 = stateSet.Freeze(Random().NextInt());
        AssertEquals("Sorted set modified while freezing?", stateSet, frozen1);
        AssertEquals("Frozen sets were not equal", frozen0, frozen1);
    }

    public virtual void TestMapCutover()
    {
        StateSet set = new StateSet(10);
        for (int i = 0; i < 35; i++)
        {
            // No duplicates so there are enough elements to trigger impl cutover
            set.Incr(i);
        }

        AssertThat(set.Size(), GreaterThan(32));
        for (int i = 0; i < 35; i++)
        {
            // This is pretty much the worst case, perf wise
            set.Decr(i);
        }

        AssertThat(set.Size(), EqualTo(0));
    }

    public virtual void TestModify()
    {
        StateSet set = new StateSet(2);
        set.Incr(1);
        set.Incr(2);
        FrozenIntSet set2 = set.Freeze(0);
        AssertEquals(set, set2);
        set.Incr(1);
        AssertEquals(set, set2);
        set.Decr(1);
        AssertEquals(set, set2);
        set.Decr(1);
        AssertNotEquals<IntSet>(set, set2);
    }

    public virtual void TestHashCode()
    {
        StateSet set = new StateSet(1000);
        StateSet set2 = new StateSet(100);
        for (int i = 0; i < 100; i++)
        {
            set.Incr(i);
            set2.Incr(99 - i);
        }

        AssertEquals(set.GetHashCode(), set2.GetHashCode());
    }
}
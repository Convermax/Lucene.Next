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

namespace Lucene.Index;
public class TestApproximatePriorityQueue : LuceneTestCase
{
    public virtual void TestBasics()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(8L, 8L);
        pq.Add(32L, 32L);
        pq.Add(0L, 0L);
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(32L), pq.Poll(((_) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(8L), pq.Poll(((_) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(0L), pq.Poll(((_) => true)));
        AssertTrue(pq.IsEmpty());
        AssertNull(pq.Poll(((_) => true)));
    }

    public virtual void TestPollThenAdd()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(8L, 8L);
        AssertEquals(Long.ValueOf(8L), pq.Poll(((_) => true)));
        AssertNull(pq.Poll(((_) => true)));
        pq.Add(0L, 0L);
        AssertEquals(Long.ValueOf(0L), pq.Poll(((_) => true)));
        AssertNull(pq.Poll(((_) => true)));
        pq.Add(0L, 0L);
        AssertEquals(Long.ValueOf(0L), pq.Poll(((_) => true)));
        AssertNull(pq.Poll(((_) => true)));
    }

    public virtual void TestCollision()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(2L, 2L);
        pq.Add(1L, 1L);
        pq.Add(0L, 0L);
        // Same nlz as 2
        pq.Add(3L, 3L);
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(2L), pq.Poll(((_) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(1L), pq.Poll(((_) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(3L), pq.Poll(((_) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(0L), pq.Poll(((_) => true)));
        AssertTrue(pq.IsEmpty());
        AssertNull(pq.Poll(((_) => true)));
    }

    public virtual void TestPollWithPredicate()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(8L, 8L);
        pq.Add(32L, 32L);
        pq.Add(0L, 0L);
        AssertEquals(8L, pq.Poll(((x) => x == 8)));
        AssertNull(pq.Poll(((x) => x == 8)));
        AssertFalse(pq.IsEmpty());
    }

    public virtual void TestCollisionPollWithPredicate()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(2L, 2L);
        pq.Add(1L, 1L);
        pq.Add(0L, 0L);
        // Same nlz as 2
        pq.Add(3L, 3L);
        AssertEquals(1L, pq.Poll(((x) => x % 2 == 1)));
        AssertEquals(3L, pq.Poll(((x) => x % 2 == 1)));
        AssertNull(pq.Poll(((x) => x % 2 == 1)));
        AssertFalse(pq.IsEmpty());
    }

    public virtual void TestRemove()
    {
        ApproximatePriorityQueue<J2N.Numerics.Int64> pq = new ApproximatePriorityQueue<J2N.Numerics.Int64>();
        pq.Add(8L, 8L);
        pq.Add(32L, 32L);
        pq.Add(0L, 0L);
        AssertFalse(pq.Remove(16L));
        AssertFalse(pq.Remove(9L));
        AssertTrue(pq.Remove(8L));
        AssertTrue(pq.Remove(0L));
        AssertFalse(pq.Remove(0L));
        AssertTrue(pq.Remove(32L));
        AssertTrue(pq.IsEmpty());
    }
}
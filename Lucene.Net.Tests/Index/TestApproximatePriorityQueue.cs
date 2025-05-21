using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestApproximatePriorityQueue : LuceneTestCase
{
    public virtual void TestBasics()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(8, 8);
        pq.Add(32, 32);
        pq.Add(0, 0);
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(32), pq.Poll(((x) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(8), pq.Poll(((x) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(0), pq.Poll(((x) => true)));
        AssertTrue(pq.IsEmpty());
        AssertNull(pq.Poll(((x) => true)));
    }

    public virtual void TestPollThenAdd()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(8, 8);
        AssertEquals(Long.ValueOf(8), pq.Poll(((x) => true)));
        AssertNull(pq.Poll(((x) => true)));
        pq.Add(0, 0);
        AssertEquals(Long.ValueOf(0), pq.Poll(((x) => true)));
        AssertNull(pq.Poll(((x) => true)));
        pq.Add(0, 0);
        AssertEquals(Long.ValueOf(0), pq.Poll(((x) => true)));
        AssertNull(pq.Poll(((x) => true)));
    }

    public virtual void TestCollision()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(2, 2);
        pq.Add(1, 1);
        pq.Add(0, 0);
        // Same nlz as 2
        pq.Add(3, 3);
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(2), pq.Poll(((x) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(1), pq.Poll(((x) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(3), pq.Poll(((x) => true)));
        AssertFalse(pq.IsEmpty());
        AssertEquals(Long.ValueOf(0), pq.Poll(((x) => true)));
        AssertTrue(pq.IsEmpty());
        AssertNull(pq.Poll(((x) => true)));
    }

    public virtual void TestPollWithPredicate()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(8, 8);
        pq.Add(32, 32);
        pq.Add(0, 0);
        AssertEquals(Long.ValueOf(8), pq.Poll(((x) => x == 8)));
        AssertNull(pq.Poll(((x) => x == 8)));
        AssertFalse(pq.IsEmpty());
    }

    public virtual void TestCollisionPollWithPredicate()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(2, 2);
        pq.Add(1, 1);
        pq.Add(0, 0);
        // Same nlz as 2
        pq.Add(3, 3);
        AssertEquals(Long.ValueOf(1), pq.Poll(((x) => x % 2 == 1)));
        AssertEquals(Long.ValueOf(3), pq.Poll(((x) => x % 2 == 1)));
        AssertNull(pq.Poll(((x) => x % 2 == 1)));
        AssertFalse(pq.IsEmpty());
    }

    public virtual void TestRemove()
    {
        ApproximatePriorityQueue<long> pq = new ApproximatePriorityQueue();
        pq.Add(8, 8);
        pq.Add(32, 32);
        pq.Add(0, 0);
        AssertFalse(pq.Remove(16));
        AssertFalse(pq.Remove(9));
        AssertTrue(pq.Remove(8));
        AssertTrue(pq.Remove(0));
        AssertFalse(pq.Remove(0));
        AssertTrue(pq.Remove(32));
        AssertTrue(pq.IsEmpty());
    }
}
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

namespace Org.Apache.Lucene.Search;
public class TestMaxScoreAccumulator : LuceneTestCase
{
    public virtual void TestSimple()
    {
        MaxScoreAccumulator acc = new MaxScoreAccumulator();
        acc.Accumulate(0, 0F);
        AssertEquals(0F, acc.Get().Score(), 0);
        AssertEquals(0, acc.Get().DocId(), 0);
        acc.Accumulate(10, 0F);
        AssertEquals(0F, acc.Get().Score(), 0);
        AssertEquals(0, acc.Get().DocId(), 0);
        acc.Accumulate(100, 1000F);
        AssertEquals(1000F, acc.Get().Score(), 0);
        AssertEquals(100, acc.Get().DocId(), 0);
        acc.Accumulate(1000, 5F);
        AssertEquals(1000F, acc.Get().Score(), 0);
        AssertEquals(100, acc.Get().DocId(), 0);
        acc.Accumulate(99, 1000F);
        AssertEquals(1000F, acc.Get().Score(), 0);
        AssertEquals(99, acc.Get().DocId(), 0);
        acc.Accumulate(1000, 1001F);
        AssertEquals(1001F, acc.Get().Score(), 0);
        AssertEquals(1000, acc.Get().DocId(), 0);
        acc.Accumulate(10, 1001F);
        AssertEquals(1001F, acc.Get().Score(), 0);
        AssertEquals(10, acc.Get().DocId(), 0);
        acc.Accumulate(100, 1001F);
        AssertEquals(1001F, acc.Get().Score(), 0);
        AssertEquals(10, acc.Get().DocId(), 0);
    }

    public virtual void TestRandom()
    {
        MaxScoreAccumulator acc = new MaxScoreAccumulator();
        int numDocs = AtLeast(100);
        int maxDocs = AtLeast(10000);
        MaxScoreAccumulator.DocAndScore max = new MaxScoreAccumulator.DocAndScore(-1, -1);
        for (int i = 0; i < numDocs; i++)
        {
            MaxScoreAccumulator.DocAndScore res = new MaxScoreAccumulator.DocAndScore(Random().NextInt(maxDocs), Random().NextFloat());
            acc.Accumulate(res.DocId(), res.Score());
            if (res.CompareTo(max) > 0)
            {
                max = res;
            }
        }

        AssertEquals(max, acc.Get());
    }
}
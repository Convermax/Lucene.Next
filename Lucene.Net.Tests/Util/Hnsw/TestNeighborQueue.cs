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

namespace Lucene.Util.Hnsw;
public class TestNeighborQueue : LuceneTestCase
{
    public virtual void TestNeighborsProduct()
    {
        // make sure we have the sign correct
        NeighborQueue nn = new NeighborQueue(2, false);
        AssertTrue(nn.InsertWithOverflow(2, 0.5F));
        AssertTrue(nn.InsertWithOverflow(1, 0.2F));
        AssertTrue(nn.InsertWithOverflow(3, 1F));
        AssertEquals(0.5F, nn.TopScore(), 0);
        nn.Pop();
        AssertEquals(1F, nn.TopScore(), 0);
        nn.Pop();
    }

    public virtual void TestNeighborsMaxHeap()
    {
        NeighborQueue nn = new NeighborQueue(2, true);
        AssertTrue(nn.InsertWithOverflow(2, 2));
        AssertTrue(nn.InsertWithOverflow(1, 1));
        AssertFalse(nn.InsertWithOverflow(3, 3));
        AssertEquals(2F, nn.TopScore(), 0);
        nn.Pop();
        AssertEquals(1F, nn.TopScore(), 0);
    }

    public virtual void TestTopMaxHeap()
    {
        NeighborQueue nn = new NeighborQueue(2, true);
        nn.Add(1, 2);
        nn.Add(2, 1);
        // lower scores are better; highest score on top
        AssertEquals(2, nn.TopScore(), 0);
        AssertEquals(1, nn.TopNode());
    }

    public virtual void TestTopMinHeap()
    {
        NeighborQueue nn = new NeighborQueue(2, false);
        nn.Add(1, 0.5F);
        nn.Add(2, -0.5F);
        // higher scores are better; lowest score on top
        AssertEquals(-0.5F, nn.TopScore(), 0);
        AssertEquals(2, nn.TopNode());
    }

    public virtual void TestVisitedCount()
    {
        NeighborQueue nn = new NeighborQueue(2, false);
        nn.SetVisitedCount(100);
        AssertEquals(100, nn.VisitedCount());
    }

    public virtual void TestClear()
    {
        NeighborQueue nn = new NeighborQueue(2, false);
        nn.Add(1, 1.1F);
        nn.Add(2, -2.2F);
        nn.SetVisitedCount(42);
        nn.MarkIncomplete();
        nn.Clear();
        AssertEquals(0, nn.Size());
        AssertEquals(0, nn.VisitedCount());
        AssertFalse(nn.Incomplete());
    }

    public virtual void TestMaxSizeQueue()
    {
        NeighborQueue nn = new NeighborQueue(2, false);
        nn.Add(1, 1);
        nn.Add(2, 2);
        AssertEquals(2, nn.Size());
        AssertEquals(1, nn.TopNode());
        // insertWithOverflow does not extend the queue
        nn.InsertWithOverflow(3, 3);
        AssertEquals(2, nn.Size());
        AssertEquals(2, nn.TopNode());
        // add does extend the queue beyond maxSize
        nn.Add(4, 1);
        AssertEquals(3, nn.Size());
    }

    public virtual void TestUnboundedQueue()
    {
        NeighborQueue nn = new NeighborQueue(1, true);
        float maxScore = -2;
        int maxNode = -1;
        for (int i = 0; i < 256; i++)
        {
            // initial size is 32
            float score = Random().NextFloat();
            if (score > maxScore)
            {
                maxScore = score;
                maxNode = i;
            }

            nn.Add(i, score);
        }

        AssertEquals(maxScore, nn.TopScore(), 0);
        AssertEquals(maxNode, nn.TopNode());
    }

    public virtual void TestInvalidArguments()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new NeighborQueue(0, false)));
    }

    public virtual void TestToString()
    {
        AssertEquals("Neighbors[0]", new NeighborQueue(2, false).ToString());
    }
}
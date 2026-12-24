using Lucene.Util;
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

namespace Lucene.Tests.Util;

public class TestWorstCaseTestBehavior : LuceneTestCase
{
    [SkippableFact]
    public virtual void TestThreadLeak()
    {
        ThreadWrapper t = new AnonymousThreadWrapper();
        t.Start();
        while (!t.IsAlive())
        {
            Thread.Yield();
        } // once alive, leave it to run outside of the test scope.
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public override void Run()
        {
            try
            {
                Thread.Sleep(10000);
            }
            catch (InterruptedException _)
            {
            }
        }
    }

    [SkippableFact]
    public virtual void TestLaaaaaargeOutput()
    {
        string message = "I will not OOM on large output";
        int howMuch = 250 * 1024 * 1024;
        for (int i = 0; i < howMuch; i++)
        {
            if (i > 0)
                DummySystem.@out.Print(",\n");
            DummySystem.@out.Print(message);
            // approximately.
            howMuch -= message.Length;
        }

        DummySystem.@out.Println(".");
    }

    [SkippableFact]
    public virtual void TestProgressiveOutput()
    {
        for (int i = 0; i < 20; i++)
        {
            DummySystem.@out.Println("Emitting sysout line: " + i);
            DummySystem.err.Println("Emitting syserr line: " + i);
            DummySystem.@out.Flush();
            DummySystem.err.Flush();
            RandomizedTest.Sleep(1000);
        }
    }

    [SkippableFact]
    public virtual void TestUncaughtException()
    {
        ThreadWrapper t = new AnonymousThreadWrapper1();
        t.Start();
        t.Join();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            throw new Exception("foobar");
        }
    }

    [SkippableFact]
    [Timeout(millis: 500)]
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestTimeout()
    {
        Thread.Sleep(5000);
    }

    [SkippableFact]
    [Timeout(millis: 1000)]
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestZombie()
    {
        while (true)
        {
            try
            {
                Thread.Sleep(1000);
            }
            catch (InterruptedException _)
            {
            }
        }
    }
}

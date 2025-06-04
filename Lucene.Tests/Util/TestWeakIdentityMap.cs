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

namespace Lucene.Util;
public class TestWeakIdentityMap : LuceneTestCase
{
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestSimpleHashMap()
    {
        WeakIdentityMap<string, string> map = WeakIdentityMap<string, string>.NewHashMap<string, string>(Random().NextBoolean());
        // we keep strong references to the keys,
        // so WeakIdentityMap will not forget about them:
        string key1 = new string ("foo");
        string key2 = new string ("foo");
        string key3 = new string ("foo");
        AssertNotSame(key1, key2);
        AssertEquals(key1, key2);
        AssertNotSame(key1, key3);
        AssertEquals(key1, key3);
        AssertNotSame(key2, key3);
        AssertEquals(key2, key3);
        // try null key & check its iterator also return null:
        map.Put(null, "null");
        {
            IEnumerator<string> subit = map.KeyIterator();
            AssertTrue(subit.MoveNext());
            AssertNull(subit.Current);
            AssertFalse(subit.MoveNext());
            AssertFalse(subit.MoveNext());
        }

        // 2 more keys:
        map.Put(key1, "bar1");
        map.Put(key2, "bar2");
        AssertEquals(3, map.Size());
        AssertEquals("bar1", map[key1]);
        AssertEquals("bar2", map[key2]);
        AssertEquals(null, map[key3]);
        AssertEquals("null", map[null ]);
        AssertTrue(map.ContainsKey(key1));
        AssertTrue(map.ContainsKey(key2));
        AssertFalse(map.ContainsKey(key3));
        AssertTrue(map.ContainsKey(null));
        // repeat and check that we have no double entries
        map.Put(key1, "bar1");
        map.Put(key2, "bar2");
        map.Put(null, "null");
        AssertEquals(3, map.Size());
        AssertEquals("bar1", map[key1]);
        AssertEquals("bar2", map[key2]);
        AssertEquals(null, map[key3]);
        AssertEquals("null", map[null ]);
        AssertTrue(map.ContainsKey(key1));
        AssertTrue(map.ContainsKey(key2));
        AssertFalse(map.ContainsKey(key3));
        AssertTrue(map.ContainsKey(null));
        map.Remove(null);
        AssertEquals(2, map.Size());
        map.Remove(key1);
        AssertEquals(1, map.Size());
        map.Put(key1, "bar1");
        map.Put(key2, "bar2");
        map.Put(key3, "bar3");
        AssertEquals(3, map.Size());
        int c = 0, keysAssigned = 0;
        for (IPeekableEnumerator<string> subit = map.KeyIterator(); subit.HasNext();)
        {
            // try again, should return same result!
            AssertTrue(subit.HasNext());
            string k = subit.Next();
            AssertTrue(k == key1 || k == key2 || k == key3);
            keysAssigned += (k == key1) ? 1 : ((k == key2) ? 2 : 4);
            c++;
        }

        AssertEquals(3, c);
        AssertEquals("all keys must have been seen", 1 + 2 + 4, keysAssigned);
        c = 0;
        for (IEnumerator<string> subit = map.ValueIterator(); subit.MoveNext();)
        {
            string v = subit.Current;
            AssertTrue(v.StartsWith("bar"));
            c++;
        }

        AssertEquals(3, c);
        // clear strong refs
        key1 = key2 = key3 = null;
        // check that GC does not cause problems in reap() method, wait 1 second and let GC work:
        int size = map.Size();
        for (int i = 0; size > 0 && i < 10; i++)
            try
            {
                RunFinalization();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                int newSize = map.Size();
                AssertTrue("previousSize(" + size + ")>=newSize(" + newSize + ")", size >= newSize);
                size = newSize;
                Thread.Sleep(100L);
                c = 0;
                for (IEnumerator<string> subit = map.KeyIterator(); subit.MoveNext();)
                {
                    AssertNotNull(subit.Current);
                    c++;
                }

                newSize = map.Size();
                AssertTrue("previousSize(" + size + ")>=iteratorSize(" + c + ")", size >= c);
                AssertTrue("iteratorSize(" + c + ")>=newSize(" + newSize + ")", c >= newSize);
                size = newSize;
            }
            catch (InterruptedException _)
            {
            }

        map.Clear();
        AssertEquals(0, map.Size());
        AssertTrue(map.IsEmpty());
        IPeekableEnumerator<string> it = map.KeyIterator();
        AssertFalse(it.HasNext());
        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
        key1 = new string ("foo");
        key2 = new string ("foo");
        map.Put(key1, "bar1");
        map.Put(key2, "bar2");
        AssertEquals(2, map.Size());
        map.Clear();
        AssertEquals(0, map.Size());
        AssertTrue(map.IsEmpty());
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestConcurrentHashMap()
    {
        // don't make threadCount and keyCount random, otherwise easily OOMs or fails otherwise:
        int threadCount = TEST_NIGHTLY ? 8 : 2;
        int keyCount = 1024;
        ExecutorService exec = Executors.NewFixedThreadPool(threadCount, new NamedThreadFactory("testConcurrentHashMap"));
        WeakIdentityMap<object, int> map = WeakIdentityMap<object, int>.NewConcurrentHashMap<object, int>(Random().NextBoolean());
        // we keep strong references to the keys,
        // so WeakIdentityMap will not forget about them:
        AtomicReferenceArray<object> keys = new AtomicReferenceArray<object>(keyCount);
        for (int j = 0; j < keyCount; j++)
        {
            keys[j] = new object ();
        }

        try
        {
            for (int t = 0; t < threadCount; t++)
            {
                Random rnd = new Random(Random().NextInt());
                exec.Execute(new AnonymousRunnable(rnd, keyCount,keys,map).Run);
            }
        }
        finally
        {
            exec.Shutdown();
            while (!exec.AwaitTermination(1000L, TimeUnit.MILLISECONDS))
            {
            }
        }

        // clear strong refs
        for (int j = 0; j < keyCount; j++)
        {
            keys[j] = null;
        }

        // check that GC does not cause problems in reap() method:
        int size = map.Size();
        for (int i = 0; size > 0 && i < 10; i++)
            try
            {
                RunFinalization();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                int newSize = map.Size();
                AssertTrue("previousSize(" + size + ")>=newSize(" + newSize + ")", size >= newSize);
                size = newSize;
                Thread.Sleep(100L);
                int c = 0;
                for (IEnumerator<object> it = map.KeyIterator(); it.MoveNext();)
                {
                    AssertNotNull(it.Current);
                    c++;
                }

                newSize = map.Size();
                AssertTrue("previousSize(" + size + ")>=iteratorSize(" + c + ")", size >= c);
                AssertTrue("iteratorSize(" + c + ")>=newSize(" + newSize + ")", c >= newSize);
                size = newSize;
            }
            catch (InterruptedException _)
            {
            }
    }

    private sealed class AnonymousRunnable/* : Runnable*/
    {
        private Random rnd;
        private int keyCount;
        private AtomicReferenceArray<object> keys;
        private WeakIdentityMap<object, int> map;

        public AnonymousRunnable(Random rnd, int keyCount, AtomicReferenceArray<object> keys, WeakIdentityMap<object, int> map)
        {
            this.rnd = rnd;
            this.keyCount = keyCount;
            this.keys = keys;
            this.map = map;
        }

        public override void Run()
        {
            int count = AtLeast(rnd, 10000);
            for (int i = 0; i < count; i++)
            {
                int j = rnd.NextInt(keyCount);
                switch (rnd.NextInt(5))
                {
                    case 0:
                        map.Put(keys[j], j);
                        break;
                    case 1:
                        int v = map[keys[j]];
                        if (v != null)
                        {
                            AssertEquals(j, v);
                        }

                        break;
                    case 2:
                        map.Remove(keys[j]);
                        break;
                    case 3:
                        // renew key, the old one will be GCed at some time:
                        keys[j] = new object ();
                        break;
                    case 4:
                        // check iterator still working
                        for (IEnumerator<object> it = map.KeyIterator(); it.MoveNext();)
                        {
                            AssertNotNull(it.Current);
                        }

                        break;
                    default:
                        Fail("Should not get here.");
                        break;
                }
            }
        }
    }

    [SuppressForbidden(reason: "requires to run finalization")]
    private static void RunFinalization()
    {
        DummySystem.RunFinalization();
    }
}

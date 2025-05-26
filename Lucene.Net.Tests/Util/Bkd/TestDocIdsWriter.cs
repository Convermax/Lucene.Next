using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Bkd;
public class TestDocIdsWriter : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int[] docIDs = new int[1 + Random().NextInt(5000)];
                int bpv = TestUtil.NextInt(Random(), 1, 32);
                for (int i = 0; i < docIDs.Length; ++i)
                {
                    docIDs[i] = TestUtil.NextInt(Random(), 0, (1 << bpv) - 1);
                }

                Test(dir, docIDs);
            }
        }
    }

    public virtual void TestSorted()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int[] docIDs = new int[1 + Random().NextInt(5000)];
                int bpv = TestUtil.NextInt(Random(), 1, 32);
                for (int i = 0; i < docIDs.Length; ++i)
                {
                    docIDs[i] = TestUtil.NextInt(Random(), 0, (1 << bpv) - 1);
                }

                DummyArrays.Sort(docIDs);
                Test(dir, docIDs);
            }
        }
    }

    public virtual void TestCluster()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int[] docIDs = new int[1 + Random().NextInt(5000)];
                int min = Random().NextInt(1000);
                int bpv = TestUtil.NextInt(Random(), 1, 16);
                for (int i = 0; i < docIDs.Length; ++i)
                {
                    docIDs[i] = min + TestUtil.NextInt(Random(), 0, (1 << bpv) - 1);
                }

                Test(dir, docIDs);
            }
        }
    }

    public virtual void TestBitSet()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int size = 1 + Random().NextInt(5000);
                HashSet<int> set = CollectionUtil.NewHashSet(size);
                int small = Random().NextInt(1000);
                while (set.Count < size)
                {
                    set.Add(small + Random().NextInt(size * 16));
                }

                int[] docIDs = set.Stream().MapToInt(((t) => t)).Sorted().ToArray();
                Test(dir, docIDs);
            }
        }
    }

    public virtual void TestContinuousIds()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int size = 1 + Random().NextInt(5000);
                int[] docIDs = new int[size];
                int start = Random().NextInt(1000000);
                for (int i = 0; i < docIDs.Length; i++)
                {
                    docIDs[i] = start + i;
                }

                Test(dir, docIDs);
            }
        }
    }

    private void Test(Org.Apache.Lucene.Store.Directory dir, int[] ints)
    {
        long len;
        DocIdsWriter docIdsWriter = new DocIdsWriter(ints.Length);
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("tmp", IOContext.DEFAULT))
        {
            docIdsWriter.WriteDocIds(ints, 0, ints.Length, @out);
            len = @out.GetFilePointer();
            if (Random().NextBoolean())
            {
                // garbage
                @out.WriteLong(0);
            }
        }

        using (IndexInput @in = dir.OpenInput("tmp", IOContext.READONCE))
        {
            int[] read = new int[ints.Length];
            docIdsWriter.ReadInts(@in, ints.Length, read);
            AssertArrayEquals(ints, read);
            AssertEquals(len, @in.GetFilePointer());
        }

        using (IndexInput @in = dir.OpenInput("tmp", IOContext.READONCE))
        {
            int[] read = new int[ints.Length];
            docIdsWriter.ReadInts(@in, ints.Length, new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor());
            AssertArrayEquals(ints, read);
            AssertEquals(len, @in.GetFilePointer());
        }

        dir.DeleteFile("tmp");
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        internal int i = 0;
        public void Visit(int docID)
        {
            read[i++] = docID;
        }

        public void Visit(int docID, byte[] packedValue)
        {
            throw new NotSupportedException();
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            throw new NotSupportedException();
        }
    }

    // This simple test tickles a JVM C2 JIT crash on JDK's less than 21.0.1
    // Crashes only when run with HotSpot C2.
    // Regardless of whether C2 is enabled or not, the test should never fail.
    public virtual void TestCrash()
    {
        AssumeTrue("Requires HotSpot C2 compiler (won't work on client VM).", Constants.IS_HOTSPOT_VM && !Constants.IS_CLIENT_VM);
        int itrs = AtLeast(100);
        for (int i = 0; i < itrs; i++)
        {
            using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
            using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null)))
            {
                for (int d = 0; d < 20000; d++)
                {
                    iw.AddDocument(List.Of(new IntPoint("foo", 0), new SortedNumericDocValuesField("bar", 0)));
                }
            }
        }
    }
}
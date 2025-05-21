using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
public class TestStoredFieldsInt : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int numIters = AtLeast(100);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < numIters; ++iter)
            {
                int[] values = new int[Random().NextInt(5000) + 1];
                int bpv = TestUtil.NextInt(Random(), 1, 31);
                for (int i = 0; i < values.Length; ++i)
                {
                    values[i] = TestUtil.NextInt(Random(), 0, (1 << bpv) - 1);
                }

                Test(dir, values);
            }
        }
    }

    public virtual void TestAllEquals()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int[] docIDs = new int[Random().NextInt(5000) + 1];
            int bpv = TestUtil.NextInt(Random(), 1, 31);
            DummyArrays.Fill(docIDs, TestUtil.NextInt(Random(), 0, (1 << bpv) - 1));
            Test(dir, docIDs);
        }
    }

    private void Test(Org.Apache.Lucene.Store.Directory dir, int[] ints)
    {
        long len;
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("tmp", IOContext.DEFAULT))
        {
            StoredFieldsInts.WriteInts(ints, 0, ints.Length, @out);
            len = @out.GetFilePointer();
            if (Random().NextBoolean())
            {
                // garbage
                @out.WriteLong(0);
            }
        }

        using (IndexInput @in = dir.OpenInput("tmp", IOContext.READONCE))
        {
            int offset = Random().NextInt(5);
            long[] read = new long[ints.Length + offset];
            StoredFieldsInts.ReadInts(@in, ints.Length, read, offset);
            int[] readInts = new int[ints.Length];
            for (int i = 0; i < ints.Length; i++)
            {
                readInts[i] = (int)(read[offset + i]);
            }

            AssertArrayEquals(ints, readInts);
            AssertEquals(len, @in.GetFilePointer());
        }

        dir.DeleteFile("tmp");
    }
}
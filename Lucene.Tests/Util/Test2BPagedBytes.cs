using Lucene.Store;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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
[Monster("You must increase heap to > 2 G to run this")]
public class Test2BPagedBytes : LuceneTestCase
{
    public virtual void Test()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("test2BPagedBytes"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        PagedBytes pb = new PagedBytes(15);
        Lucene.Store.IndexOutput dataOutput = dir.CreateOutput("foo", IOContext.DEFAULT);
        long netBytes = 0;
        int seed = Random().NextInt();
        long lastFP = 0;
        Random r2 = new Random(seed);
        while (netBytes < 1.1 * int.MaxValue)
        {
            int numBytes = TestUtil.NextInt(r2, 1, 32768);
            byte[] bytes = new byte[numBytes];
            r2.NextBytes(bytes);
            dataOutput.WriteBytes(bytes, bytes.Length);
            long fp = dataOutput.GetFilePointer();
            if (Asserts.Enabled && !(fp == lastFP + numBytes))
                throw new InvalidOperationException("fp==lastFP+numBytes");
            lastFP = fp;
            netBytes += numBytes;
        }

        dataOutput.Dispose();
        IndexInput input = dir.OpenInput("foo", IOContext.DEFAULT);
        pb.Copy(input, input.Length());
        input.Dispose();
        PagedBytes.Reader reader = pb.Freeze(true);
        r2 = new Random(seed);
        netBytes = 0;
        while (netBytes < 1.1 * int.MaxValue)
        {
            int numBytes = TestUtil.NextInt(r2, 1, 32768);
            byte[] bytes = new byte[numBytes];
            r2.NextBytes(bytes);
            BytesRef expected = new BytesRef(bytes);
            BytesRef actual = new BytesRef();
            reader.FillSlice(actual, netBytes, numBytes);
            AssertEquals(expected, actual);
            netBytes += numBytes;
        }

        dir.Dispose();
    }
}
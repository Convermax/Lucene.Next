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

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
public class TestMSBVLong : LuceneTestCase
{
    public virtual void TestMSBVLong()
    {
        AssertMSBVLong(long.MaxValue);
        int iter = AtLeast(10000);
        for (long i = 0; i < iter; i++)
        {
            AssertMSBVLong(i);
        }
    }

    private static void AssertMSBVLong(long l)
    {
        byte[] bytes = new byte[10];
        ByteArrayDataOutput output = new ByteArrayDataOutput(bytes);
        Lucene90BlockTreeTermsWriter.WriteMSBVLong(l, output);
        ByteArrayDataInput @in = new ByteArrayDataInput(ArrayUtil.CopyOfSubArray(bytes, 0, output.GetPosition()));
        long recovered = FieldReader.ReadMSBVLong(@in);
        AssertEquals(l + " != " + recovered, l, recovered);
    }
}
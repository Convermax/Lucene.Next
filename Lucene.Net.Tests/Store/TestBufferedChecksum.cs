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

namespace Org.Apache.Lucene.Store;
public class TestBufferedChecksum : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Checksum c = new BufferedChecksum(new CRC32());
        c.Update(1);
        c.Update(2);
        c.Update(3);
        AssertEquals(1438416925L, c.GetValue());
    }

    public virtual void TestRandom()
    {
        Checksum c1 = new CRC32();
        Checksum c2 = new BufferedChecksum(new CRC32());
        int iterations = AtLeast(10000);
        for (int i = 0; i < iterations; i++)
        {
            switch (Random().NextInt(4))
            {
                case 0:
                    // update(byte[], int, int)
                    int length = Random().NextInt(1024);
                    byte[] bytes = new byte[length];
                    Random().NextBytes(bytes);
                    c1.Update(bytes, 0, bytes.Length);
                    c2.Update(bytes, 0, bytes.Length);
                    break;
                case 1:
                    // update(int)
                    int b = Random().NextInt(256);
                    c1.Update(b);
                    c2.Update(b);
                    break;
                case 2:
                    // reset()
                    c1.Reset();
                    c2.Reset();
                    break;
                case 3:
                    // getValue()
                    AssertEquals(c1.GetValue(), c2.GetValue());
                    break;
            }
        }

        AssertEquals(c1.GetValue(), c2.GetValue());
    }
}
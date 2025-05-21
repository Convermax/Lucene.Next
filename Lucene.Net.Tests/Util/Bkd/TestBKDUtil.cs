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

namespace Org.Apache.Lucene.Util.Bkd;
public class TestBKDUtil : LuceneTestCase
{
    public virtual void TestEquals4()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] a = new byte[sizeof(int) + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] b = new byte[sizeof(int) + bOffset];
        for (int i = 0; i < sizeof(int); ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
        }

        Array.Copy(a, aOffset, b, bOffset, 4);
        AssertTrue(BKDUtil.Equals4(a, aOffset, b, bOffset));
        for (int i = 0; i < sizeof(int); ++i)
        {
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
            AssertFalse(BKDUtil.Equals4(a, aOffset, b, bOffset));
            b[bOffset + i] = a[aOffset + i];
        }
    }

    public virtual void TestEquals8()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] a = new byte[sizeof(long)  + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] b = new byte[sizeof(long)  + bOffset];
        for (int i = 0; i < sizeof(long) ; ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
        }

        Array.Copy(a, aOffset, b, bOffset, 8);
        AssertTrue(BKDUtil.Equals8(a, aOffset, b, bOffset));
        for (int i = 0; i < sizeof(long) ; ++i)
        {
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
            AssertFalse(BKDUtil.Equals8(a, aOffset, b, bOffset));
            b[bOffset + i] = a[aOffset + i];
        }
    }

    public virtual void TestCommonPrefixLength4()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] a = new byte[sizeof(int) + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] b = new byte[sizeof(int) + bOffset];
        for (int i = 0; i < sizeof(int); ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
        }

        for (int i = 0; i < sizeof(int); ++i)
        {
            AssertEquals(i, BKDUtil.CommonPrefixLength4(a, aOffset, b, bOffset));
            b[bOffset + i] = a[aOffset + i];
        }

        AssertEquals(4, BKDUtil.CommonPrefixLength4(a, aOffset, b, bOffset));
    }

    public virtual void TestCommonPrefixLength8()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] a = new byte[sizeof(long)  + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] b = new byte[sizeof(long)  + bOffset];
        for (int i = 0; i < sizeof(long) ; ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
        }

        for (int i = 0; i < sizeof(long) ; ++i)
        {
            AssertEquals(i, BKDUtil.CommonPrefixLength8(a, aOffset, b, bOffset));
            b[bOffset + i] = a[aOffset + i];
        }

        AssertEquals(8, BKDUtil.CommonPrefixLength8(a, aOffset, b, bOffset));
    }

    public virtual void TestCommonPrefixLengthN()
    {
        int numBytes = TestUtil.NextInt(Random(), 2, 16);
        int aOffset = TestUtil.NextInt(Random(), 0, numBytes - 1);
        byte[] a = new byte[numBytes + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, numBytes - 1);
        byte[] b = new byte[numBytes + bOffset];
        for (int i = 0; i < numBytes; ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
        }

        for (int i = 0; i < numBytes; ++i)
        {
            AssertEquals(i, BKDUtil.CommonPrefixLengthN(a, aOffset, b, bOffset, numBytes));
            b[bOffset + i] = a[aOffset + i];
        }

        AssertEquals(numBytes, BKDUtil.CommonPrefixLengthN(a, aOffset, b, bOffset, numBytes));
    }
}
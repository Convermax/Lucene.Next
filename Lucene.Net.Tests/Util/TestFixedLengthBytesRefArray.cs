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

namespace Org.Apache.Lucene.Util;
public class TestFixedLengthBytesRefArray : LuceneTestCase
{
    public virtual void TestBasic()
    {
        FixedLengthBytesRefArray a = new FixedLengthBytesRefArray(sizeof(int));
        int numValues = 100;
        for (int i = 0; i < numValues; i++)
        {
            byte[] bytes = new[]
            {
                0,
                0,
                0,
                (byte)((10 - i))
            };
            a.Append(new BytesRef(bytes));
        }

        BytesRefIterator iterator = a.GetEnumerator(new AnonymousIComparer());
        BytesRef last = null;
        int count = 0;
        while (true)
        {
            BytesRef bytes = iterator.Next();
            if (bytes == null)
            {
                break;
            }

            if (last != null)
            {
                AssertTrue("count=" + count + " last=" + last + " bytes=" + bytes, last.CompareTo(bytes) < 0);
            }

            last = BytesRef.DeepCopyOf(bytes);
            count++;
        }

        AssertEquals(numValues, count);
    }

    private sealed class AnonymousIComparer : IComparer<BytesRef>
    {
        public int Compare(BytesRef a, BytesRef b)
        {
            return a.CompareTo(b);
        }
    }

    public virtual void TestRandom()
    {
        int length = TestUtil.NextInt(Random(), 4, 10);
        int count = AtLeast(10000);
        BytesRef[] values = new BytesRef[count];
        FixedLengthBytesRefArray a = new FixedLengthBytesRefArray(length);
        for (int i = 0; i < count; i++)
        {
            BytesRef value = new BytesRef(new byte[length]);
            Random().NextBytes(value.bytes);
            values[i] = value;
            a.Append(value);
        }

        DummyArrays.Sort(values);
        BytesRefIterator iterator = a.GetEnumerator(new AnonymousIComparer1());
        for (int i = 0; i < count; i++)
        {
            BytesRef next = iterator.Next();
            AssertNotNull(next);
            AssertEquals(values[i], next);
        }
    }

    private sealed class AnonymousIComparer1 : IComparer<BytesRef>
    {
        public int Compare(BytesRef a, BytesRef b)
        {
            return a.CompareTo(b);
        }
    }
}
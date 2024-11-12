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
public class TestLongsRef : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        LongsRef i = new LongsRef();
        AssertEquals(LongsRef.EMPTY_LONGS, i.longs);
        AssertEquals(0, i.offset);
        AssertEquals(0, i.length);
    }

    public virtual void TestFromLongs()
    {
        long[] longs = new long[]
        {
            1,
            2,
            3,
            4
        };
        LongsRef i = new LongsRef(longs, 0, 4);
        AssertEquals(longs, i.longs);
        AssertEquals(0, i.offset);
        AssertEquals(4, i.length);
        LongsRef i2 = new LongsRef(longs, 1, 3);
        AssertEquals(new LongsRef(new long[] { 2, 3, 4 }, 0, 3), i2);
        AssertFalse(i.Equals(i2));
    }

    public virtual void TestInvalidDeepCopy()
    {
        LongsRef from = new LongsRef(new long[] { 1, 2 }, 0, 2);
        // now invalid
        from.offset += 1;
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            LongsRef.DeepCopyOf(from);
        }));
    }
}
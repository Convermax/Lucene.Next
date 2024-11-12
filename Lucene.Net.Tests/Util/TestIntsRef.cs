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
public class TestIntsRef : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        IntsRef i = new IntsRef();
        AssertEquals(IntsRef.EMPTY_INTS, i.ints);
        AssertEquals(0, i.offset);
        AssertEquals(0, i.length);
    }

    public virtual void TestFromInts()
    {
        int[] ints = new int[]
        {
            1,
            2,
            3,
            4
        };
        IntsRef i = new IntsRef(ints, 0, 4);
        AssertEquals(ints, i.ints);
        AssertEquals(0, i.offset);
        AssertEquals(4, i.length);
        IntsRef i2 = new IntsRef(ints, 1, 3);
        AssertEquals(new IntsRef(new int[] { 2, 3, 4 }, 0, 3), i2);
        AssertFalse(i.Equals(i2));
    }

    public virtual void TestInvalidDeepCopy()
    {
        IntsRef from = new IntsRef(new int[] { 1, 2 }, 0, 2);
        // now invalid
        from.offset += 1;
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            IntsRef.DeepCopyOf(from);
        }));
    }
}
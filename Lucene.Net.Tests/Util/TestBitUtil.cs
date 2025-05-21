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
public class TestBitUtil : LuceneTestCase
{
    public virtual void TestIsZeroOrPowerOfTwo()
    {
        AssertTrue(BitUtil.IsZeroOrPowerOfTwo(0));
        for (int shift = 0; shift <= 31; ++shift)
        {
            AssertTrue(BitUtil.IsZeroOrPowerOfTwo(1 << shift));
        }

        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(3));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(5));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(6));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(7));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(9));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(int.MaxValue));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(int.MaxValue + 2));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(-1));
    }
}
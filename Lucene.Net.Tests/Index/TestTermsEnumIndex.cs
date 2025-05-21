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

namespace Org.Apache.Lucene.Index;
public class TestTermsEnumIndex : LuceneTestCase
{
    public virtual void TestPrefix8ToComparableUnsignedLong()
    {
        byte[] b = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9,
            10,
            11,
            12
        };
        AssertEquals(0, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 1, 0)));
        AssertEquals(4 << 56, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 1)));
        AssertEquals((4 << 56) | (5 << 48), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 2)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 3)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 4)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32) | (8 << 24), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 5)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32) | (8 << 24) | (9 << 16), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 6)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32) | (8 << 24) | (9 << 16) | (10 << 8), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 7)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32) | (8 << 24) | (9 << 16) | (10 << 8) | 11, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 8)));
        AssertEquals((4 << 56) | (5 << 48) | (6 << 40) | (7 << 32) | (8 << 24) | (9 << 16) | (10 << 8) | 11, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 9)));
    }
}
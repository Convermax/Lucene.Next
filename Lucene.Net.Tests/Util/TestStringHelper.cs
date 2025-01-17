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
public class TestStringHelper : LuceneTestCase
{
    public virtual void TestBytesDifference()
    {
        BytesRef left = NewBytesRef("foobar");
        BytesRef right = NewBytesRef("foozo");
        AssertEquals(3, StringHelper.BytesDifference(left, right));
        AssertEquals(2, StringHelper.BytesDifference(NewBytesRef("foo"), NewBytesRef("for")));
        AssertEquals(2, StringHelper.BytesDifference(NewBytesRef("foo1234"), NewBytesRef("for1234")));
        AssertEquals(1, StringHelper.BytesDifference(NewBytesRef("foo"), NewBytesRef("fz")));
        AssertEquals(0, StringHelper.BytesDifference(NewBytesRef("foo"), NewBytesRef("g")));
        AssertEquals(3, StringHelper.BytesDifference(NewBytesRef("foo"), NewBytesRef("food")));
        // we can detect terms are out of order if we see a duplicate
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            StringHelper.BytesDifference(NewBytesRef("ab"), NewBytesRef("ab"));
        }));
    }

    public virtual void TestStartsWith()
    {
        BytesRef @ref = NewBytesRef("foobar");
        BytesRef slice = NewBytesRef("foo");
        AssertTrue(StringHelper.StartsWith(@ref, slice));
    }

    public virtual void TestEndsWith()
    {
        BytesRef @ref = NewBytesRef("foobar");
        BytesRef slice = NewBytesRef("bar");
        AssertTrue(StringHelper.EndsWith(@ref, slice));
    }

    public virtual void TestStartsWithWhole()
    {
        BytesRef @ref = NewBytesRef("foobar");
        BytesRef slice = NewBytesRef("foobar");
        AssertTrue(StringHelper.StartsWith(@ref, slice));
    }

    public virtual void TestEndsWithWhole()
    {
        BytesRef @ref = NewBytesRef("foobar");
        BytesRef slice = NewBytesRef("foobar");
        AssertTrue(StringHelper.EndsWith(@ref, slice));
    }

    public virtual void TestMurmurHash3()
    {
        // Hashes computed using murmur3_32 from https://code.google.com/p/pyfasthash
        AssertEquals(unchecked((int)0xf6a5c420), StringHelper.Murmurhash3_x86_32(NewBytesRef("foo"), 0));
        AssertEquals(unchecked((int)0xcd018ef6), StringHelper.Murmurhash3_x86_32(NewBytesRef("foo"), 16));
        AssertEquals(0x111e7435, StringHelper.Murmurhash3_x86_32(NewBytesRef("You want weapons? We're in a library! Books! The best weapons in the world!"), 0));
        AssertEquals(0x2c628cd0, StringHelper.Murmurhash3_x86_32(NewBytesRef("You want weapons? We're in a library! Books! The best weapons in the world!"), 3476));
    }

    public virtual void TestSortKeyLength()
    {
        AssertEquals(3, StringHelper.SortKeyLength(NewBytesRef("foo"), NewBytesRef("for")));
        AssertEquals(3, StringHelper.SortKeyLength(NewBytesRef("foo1234"), NewBytesRef("for1234")));
        AssertEquals(2, StringHelper.SortKeyLength(NewBytesRef("foo"), NewBytesRef("fz")));
        AssertEquals(1, StringHelper.SortKeyLength(NewBytesRef("foo"), NewBytesRef("g")));
        AssertEquals(4, StringHelper.SortKeyLength(NewBytesRef("foo"), NewBytesRef("food")));
        // we can detect terms are out of order if we see a duplicate
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            StringHelper.SortKeyLength(NewBytesRef("ab"), NewBytesRef("ab"));
        }));
    }
}
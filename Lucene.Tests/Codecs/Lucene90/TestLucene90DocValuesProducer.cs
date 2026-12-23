using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Codecs.Lucene90;
public class TestLucene90DocValuesProducer : LuceneTestCase
{
    public virtual void TestCanTransformGcdBounds()
    {
        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, 9, 10, 64));
        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(11, long.MaxValue, 10, 64));

        long delta = -10;
        long highestSafeBound = long.MaxValue + delta;
        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(delta, highestSafeBound, delta, 64));
        AssertFalse(Lucene90DocValuesProducer.CanTransformGcdBounds(delta, highestSafeBound + 1, delta, 64));
        AssertFalse(Lucene90DocValuesProducer.CanTransformGcdBounds(highestSafeBound + 1, highestSafeBound + 1, delta, 64));
        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(delta, long.MaxValue, delta, 56));
        AssertFalse(Lucene90DocValuesProducer.CanTransformGcdBounds(delta, long.MaxValue, delta, 64));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, -1, long.MinValue, 64));
        AssertFalse(Lucene90DocValuesProducer.CanTransformGcdBounds(0, 0, long.MinValue, 64));
    }

    public virtual void TestTransformGcdBounds()
    {
        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(-3, 0, -4, 4));
        AssertArrayEquals(new long[] { 1, 2 }, Lucene90DocValuesProducer.TransformGcdBounds(-3, 0, 2, -4, 4));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, -2, -4, 4));
        AssertArrayEquals(new long[] { 0, 1 }, Lucene90DocValuesProducer.TransformGcdBounds(long.MinValue, -2, 2, -4, 4));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(1, long.MaxValue, -4, 4));
        AssertArrayEquals(new long[] { 3, long.MaxValue }, Lucene90DocValuesProducer.TransformGcdBounds(1, long.MaxValue, 2, -4, 4));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, -5, -4, 4));
        AssertNull(Lucene90DocValuesProducer.TransformGcdBounds(long.MinValue, -5, 2, -4, 4));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(11, 14, 10, 64));
        AssertNull(Lucene90DocValuesProducer.TransformGcdBounds(11, 14, 5, 10, 64));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, 10, 10, 64));
        AssertArrayEquals(new long[] { 0, 0 }, Lucene90DocValuesProducer.TransformGcdBounds(long.MinValue, 10, 5, 10, 64));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(long.MinValue, -1, long.MinValue, 64));
        AssertArrayEquals(new long[] { 0, long.MaxValue }, Lucene90DocValuesProducer.TransformGcdBounds(long.MinValue, -1, 1, long.MinValue, 64));

        AssertTrue(Lucene90DocValuesProducer.CanTransformGcdBounds(-10, long.MaxValue - 10, -10, 64));
        AssertArrayEquals(new long[] { 0, long.MaxValue }, Lucene90DocValuesProducer.TransformGcdBounds(-10, long.MaxValue - 10, 1, -10, 64));
    }
}

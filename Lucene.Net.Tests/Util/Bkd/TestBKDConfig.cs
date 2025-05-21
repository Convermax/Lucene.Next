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

namespace Org.Apache.Lucene.Util.Bkd;
public class TestBKDConfig : LuceneTestCase
{
    public virtual void TestInvalidNumDims()
    {
        ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(0, 0, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
        AssertTrue(ex.GetMessage().Contains("numDims must be 1 .. " + BKDConfig.MAX_DIMS));
    }

    public virtual void TestInvalidNumIndexedDims()
    {
        {
            ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(1, 0, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
            AssertTrue(ex.GetMessage().Contains("numIndexDims must be 1 .. " + BKDConfig.MAX_INDEX_DIMS));
        }

        {
            ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(1, 2, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
            AssertTrue(ex.GetMessage().Contains("numIndexDims cannot exceed numDims"));
        }
    }

    public virtual void TestInvalidBytesPerDim()
    {
        ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(1, 1, 0, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
        AssertTrue(ex.GetMessage().Contains("bytesPerDim must be > 0"));
    }

    public virtual void TestInvalidMaxPointsPerLeafNode()
    {
        {
            ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(1, 1, 8, -1)));
            AssertTrue(ex.GetMessage().Contains("maxPointsInLeafNode must be > 0"));
        }

        {
            ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new BKDConfig(1, 1, 8, ArrayUtil.MAX_ARRAY_LENGTH + 1)));
            AssertTrue(ex.GetMessage().Contains("maxPointsInLeafNode must be <= ArrayUtil.MAX_ARRAY_LENGTH"));
        }
    }
}
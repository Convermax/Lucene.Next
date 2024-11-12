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

namespace Lucene.Util.Bkd;
public class TestBKDConfig : LuceneTestCase
{
    public virtual void TestInvalidNumDims()
    {
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(0, 0, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
        AssertTrue(ex.GetMessage().Contains("numDims must be 1 .. " + BKDConfig.MAX_DIMS));
    }

    public virtual void TestInvalidNumIndexedDims()
    {
        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(1, 0, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
            AssertTrue(ex.GetMessage().Contains("numIndexDims must be 1 .. " + BKDConfig.MAX_INDEX_DIMS));
        }

        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(1, 2, 8, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
            AssertTrue(ex.GetMessage().Contains("numIndexDims cannot exceed numDims"));
        }
    }

    public virtual void TestInvalidBytesPerDim()
    {
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(1, 1, 0, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE)));
        AssertTrue(ex.GetMessage().Contains("bytesPerDim must be > 0"));
    }

    public virtual void TestInvalidMaxPointsPerLeafNode()
    {
        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(1, 1, 8, -1)));
            AssertTrue(ex.GetMessage().Contains("maxPointsInLeafNode must be > 0"));
        }

        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new BKDConfig(1, 1, 8, ArrayUtil.MAX_ARRAY_LENGTH + 1)));
            AssertTrue(ex.GetMessage().Contains("maxPointsInLeafNode must be <= ArrayUtil.MAX_ARRAY_LENGTH"));
        }
    }

    public virtual void TestDeduplicate()
    {
        {
            foreach (int dims in new int[]
            {
                1,
                2
            }

            )
            {
                foreach (int bytesPerDim in new int[]
                {
                    2,
                    4,
                    8,
                    16
                }

                )
                {
                    BKDConfig config = BKDConfig.Of(dims, dims, bytesPerDim, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
                    BKDConfig deduped = BKDConfig.Of(dims, dims, bytesPerDim, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
                    AssertSame(deduped, config);
                }
            }
        }

        {
            BKDConfig config = BKDConfig.Of(7, 4, 4, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
            BKDConfig deduped = BKDConfig.Of(7, 4, 4, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
            AssertSame(deduped, config);
        }

        {
            BKDConfig config = BKDConfig.Of(1, 1, 6, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
            BKDConfig deduped = BKDConfig.Of(1, 1, 6, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
            AssertNotSame(config, deduped);
        }
    }
}
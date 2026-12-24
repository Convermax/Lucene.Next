using J2N;
using Lucene.Tests.Util;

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

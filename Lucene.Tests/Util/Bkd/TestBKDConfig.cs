using Lucene.Tests.Util;

namespace Lucene.Util.Bkd;

public class TestBKDConfig : LuceneTestCase
{
    public virtual void TestInvalidNumDims()
    {
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(0, 0, 8, BKDConfig.DefaultMaxPointsInLeafNode));
        AssertTrue(ex.GetMessage().Contains("numDims must be 1 .. " + BKDConfig.MaxDims));
    }

    public virtual void TestInvalidNumIndexedDims()
    {
        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(1, 0, 8, BKDConfig.DefaultMaxPointsInLeafNode));
            AssertTrue(ex.GetMessage().Contains("numIndexDims must be 1 .. " + BKDConfig.MaxIndexDims));
        }

        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(1, 2, 8, BKDConfig.DefaultMaxPointsInLeafNode));
            AssertTrue(ex.GetMessage().Contains("numIndexDims cannot exceed numDims"));
        }
    }

    public virtual void TestInvalidBytesPerDim()
    {
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(1, 1, 0, BKDConfig.DefaultMaxPointsInLeafNode));
        AssertTrue(ex.GetMessage().Contains("bytesPerDim must be > 0"));
    }

    public virtual void TestInvalidMaxPointsPerLeafNode()
    {
        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(1, 1, 8, -1));
            AssertTrue(ex.GetMessage().Contains("maxPointsInLeafNode must be > 0"));
        }

        {
            ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new BKDConfig(1, 1, 8, ArrayUtil.MaxArrayLength + 1));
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
                    BKDConfig config = BKDConfig.Of(dims, dims, bytesPerDim, BKDConfig.DefaultMaxPointsInLeafNode);
                    BKDConfig deduped = BKDConfig.Of(dims, dims, bytesPerDim, BKDConfig.DefaultMaxPointsInLeafNode);
                    AssertSame(deduped, config);
                }
            }
        }

        {
            BKDConfig config = BKDConfig.Of(7, 4, 4, BKDConfig.DefaultMaxPointsInLeafNode);
            BKDConfig deduped = BKDConfig.Of(7, 4, 4, BKDConfig.DefaultMaxPointsInLeafNode);
            AssertSame(deduped, config);
        }

        {
            BKDConfig config = BKDConfig.Of(1, 1, 6, BKDConfig.DefaultMaxPointsInLeafNode);
            BKDConfig deduped = BKDConfig.Of(1, 1, 6, BKDConfig.DefaultMaxPointsInLeafNode);
            AssertNotSame(config, deduped);
        }
    }
}

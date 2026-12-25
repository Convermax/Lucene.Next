using static Lucene.Tests.Util.RandomLongValues;

namespace Lucene.Tests.Util;

public class TestRandomLongValues : LuceneTestCase
{
    public virtual void TestValuesStayWithinBounds()
    {
        ForEachDistribution((distribution, values) =>
        {
            for (int i = 0; i < 200; i++)
            {
                long value = values.NextValue();
                AssertTrue(distribution.Name() + " " + value, values.GetBounds().Contains(value));
            }
        });
    }

    public virtual void TestContainingBounds()
    {
        ForEachDistribution((distribution, values) =>
        {
            for (int i = 0; i < 200; i++)
            {
                Bounds bound = values.NextContainingBound();
                AssertTrue(distribution.Name() + " " + bound, bound.Contains(values.GetBounds()));
            }
        });
    }

    public virtual void TestContainedBounds()
    {
        ForEachDistribution((distribution, values) =>
        {
            for (int i = 0; i < 200; i++)
            {
                Bounds bound = values.NextContainedBound();
                AssertTrue(distribution.Name() + " " + bound, values.GetBounds().Contains(bound));
            }
        });
    }

    public virtual void TestOverlappingBounds()
    {
        ForEachDistribution((distribution, values) =>
        {
            for (int i = 0; i < 200; i++)
            {
                Bounds bound = values.NextOverlappingBound();
                AssertTrue(distribution.Name() + " " + bound, values.GetBounds().Overlaps(bound));
            }
        });
    }

    public virtual void TestConstantHasSingleValue()
    {
        RandomLongValues values = RandomLongValues.Of(Random(), Distribution.Constant);
        AssertEquals(values.GetBounds().Min(), values.GetBounds().Max());
        AssertEquals(values.GetBounds().Min(), values.NextValue());
    }

    public virtual void TestBoundsRejectInvertedRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new Bounds(2, 1));
    }

    private void ForEachDistribution(Action<Distribution, RandomLongValues> check)
    {
        foreach (Distribution distribution in Enum.GetValues<Distribution>())
        {
            for (int iter = 0; iter < 50; iter++)
            {
                RandomLongValues values = RandomLongValues.Of(Random(), distribution);
                check(distribution, values);
                values.NextBound();
            }
        }
    }
}

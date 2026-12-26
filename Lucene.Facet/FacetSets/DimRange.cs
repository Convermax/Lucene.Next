using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// Defines a single range in a <see cref="FacetSet"/> dimension.
/// </summary>
/// <param name="Min">Inclusive min</param>
/// <param name="Max">Inclusive max</param>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record DimRange(long Min, long Max)
{
    /// <summary>
    /// Creates a <see cref="DimRange"/> for the given min and max long values. This method is also suitable
    /// for int values.
    /// </summary>
    public static DimRange FromLongs(long min, bool minInclusive, long max, bool maxInclusive)
    {
        if (!minInclusive)
        {
            if (min != long.MaxValue)
            {
                min++;
            }
            else
            {
                throw new ArgumentException("Invalid min input: " + min);
            }
        }

        if (!maxInclusive)
        {
            if (max != long.MinValue)
            {
                max--;
            }
            else
            {
                throw new ArgumentException("Invalid max input: " + max);
            }
        }

        if (min > max)
        {
            throw new ArgumentException("Minimum cannot be greater than maximum, max=" + max + ", min=" + min);
        }

        return new DimRange(min, max);
    }

    /// <summary>
    /// Creates a <see cref="DimRange"/> for the given min and max double values.
    /// </summary>
    public static DimRange FromDoubles(double min, bool minInclusive, double max, bool maxInclusive)
    {
        if (double.IsNaN(min))
        {
            throw new ArgumentException("min cannot be NaN");
        }

        if (!minInclusive)
        {
            min = MathUtils.NextUp(min);
        }

        if (double.IsNaN(max))
        {
            throw new ArgumentException("max cannot be NaN");
        }

        if (!maxInclusive)
        {
            max = MathUtils.NextDown(max);
        }

        if (min > max)
        {
            throw new ArgumentException("Minimum cannot be greater than maximum");
        }

        return new DimRange(NumericUtils.DoubleToSortableLong(min), NumericUtils.DoubleToSortableLong(max));
    }

    /// <summary>
    /// Creates a <see cref="DimRange"/> for the given min and max float values.
    /// </summary>
    public static DimRange FromFloats(float min, bool minInclusive, float max, bool maxInclusive)
    {
        if (float.IsNaN(min))
        {
            throw new ArgumentException("min cannot be NaN");
        }

        if (!minInclusive)
        {
            min = MathUtils.NextUp(min);
        }

        if (float.IsNaN(max))
        {
            throw new ArgumentException("max cannot be NaN");
        }

        if (!maxInclusive)
        {
            max = MathUtils.NextDown(max);
        }

        if (min > max)
        {
            throw new ArgumentException("Minimum cannot be greater than maximum");
        }

        return new DimRange(NumericUtils.FloatToSortableInt(min), NumericUtils.FloatToSortableInt(max));
    }
}

namespace Lucene.Facet.RangeOnRange;

/// <summary>
/// Represents a long range for RangeOnRange faceting
/// </summary>
public class LongRange : Range
{
    /// <summary>
    /// Minimum (inclusive).
    /// </summary>
    public readonly long[] Min;

    /// <summary>
    /// Maximum (inclusive).
    /// </summary>
    public readonly long[] Max;

    /// <summary>
    /// Represents a single dimensional long range for RangeOnRange faceting
    /// </summary>
    /// <param name="label">the name of the range</param>
    /// <param name="minIn">the minimum</param>
    /// <param name="minInclusive">if the minimum is inclusive</param>
    /// <param name="maxIn">the maximum</param>
    /// <param name="maxInclusive">if the maximum is inclusive</param>
    public LongRange(string label, long minIn, bool minInclusive, long maxIn, bool maxInclusive) : base(label, 1)
    {
        if (minInclusive == false)
        {
            if (minIn != long.MaxValue)
            {
                minIn++;
            }
            else
            {
                FailNoMatch();
            }
        }

        if (maxInclusive == false)
        {
            if (maxIn != long.MinValue)
            {
                maxIn--;
            }
            else
            {
                FailNoMatch();
            }
        }

        if (minIn > maxIn)
        {
            FailNoMatch();
        }

        this.Min = new long[] { minIn };
        this.Max = new long[] { maxIn };
    }

    /// <summary>
    /// Represents a multidimensional long range for RangeOnRange faceting
    /// </summary>
    /// <param name="label">the name of the range</param>
    /// <param name="min">the minimum, inclusive</param>
    /// <param name="max">the maximum, inclusive</param>
    public LongRange(string label, long[] min, long[] max) : base(label, min.Length)
    {
        CheckArgs(min, max);
        this.Min = min;
        this.Max = max;
    }

    public override string ToString()
    {
        return "LongRange(label: " + Label + ", min: " + Arrays.ToString(Min) + ", max: " + Arrays.ToString(Max) + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        LongRange longRange = (LongRange)o;
        return Arrays.Equals(Min, longRange.Min) && Arrays.Equals(Max, longRange.Max) && Label.Equals(longRange.Label) && Dims == longRange.Dims;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Label, Arrays.GetHashCode(Min), Arrays.GetHashCode(Max), Dims);
    }

    private void CheckArgs(long[] min, long[] max)
    {
        if (min == null || max == null || min.Length == 0 || max.Length == 0)
        {
            FailNoMatch();
        }

        if (min.Length != max.Length)
        {
            FailNoMatch();
        }

        for (int i = 0; i < min.Length; i++)
        {
            if (min[i] > max[i])
            {
                FailNoMatch();
            }
        }
    }
}

namespace Lucene.Facet.RangeOnRange;

/// <summary>
/// Represents a double range for RangeOnRange faceting
/// </summary>
public class DoubleRange : Range
{
    /// <summary>
    /// Minimum (inclusive).
    /// </summary>
    public readonly double[] Min;

    /// <summary>
    /// Maximum (inclusive).
    /// </summary>
    public readonly double[] Max;

    /// <summary>
    /// Represents a double range for RangeOnRange faceting
    /// </summary>
    /// <param name="label">the name of the range</param>
    /// <param name="minIn">the minimum</param>
    /// <param name="minInclusive">if the minimum is inclusive</param>
    /// <param name="maxIn">the maximum</param>
    /// <param name="maxInclusive">if the maximum is inclusive</param>
    public DoubleRange(string label, double minIn, bool minInclusive, double maxIn, bool maxInclusive) : base(label, 1)
    {
        if (double.IsNaN(minIn))
        {
            throw new ArgumentException("min cannot be NaN");
        }

        if (minInclusive == false)
        {
            minIn = MathUtils.NextUp(minIn);
        }

        if (double.IsNaN(maxIn))
        {
            throw new ArgumentException("max cannot be NaN");
        }

        if (maxInclusive == false)
        {
            // Why no Math.nextDown?
            maxIn = Math.BitDecrement(maxIn);
        }

        if (minIn > maxIn)
        {
            FailNoMatch();
        }

        this.Min = new double[] { minIn };
        this.Max = new double[] { maxIn };
    }

    /// <summary>
    /// Represents a double range for RangeOnRange faceting
    /// </summary>
    /// <param name="label">the name of the range</param>
    /// <param name="min">the minimum, inclusive</param>
    /// <param name="max">the maximum, inclusive</param>
    public DoubleRange(string label, double[] min, double[] max) : base(label, min.Length)
    {
        CheckArgs(min, max);
        this.Min = min;
        this.Max = max;
    }

    public override string ToString()
    {
        return "DoubleRange(label: " + Label + ", min: " + Arrays.ToString(Min) + ", max: " + Arrays.ToString(Max) + ")";
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        DoubleRange doubleRange = (DoubleRange)o;
        return Arrays.Equals(Min, doubleRange.Min) && Arrays.Equals(Max, doubleRange.Max) && Label.Equals(doubleRange.Label) && Dims == doubleRange.Dims;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(Label, Arrays.GetHashCode(Min), Arrays.GetHashCode(Max), Dims);
    }

    /// <summary>
    /// validate the arguments
    /// </summary>
    private void CheckArgs(double[] min, double[] max)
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

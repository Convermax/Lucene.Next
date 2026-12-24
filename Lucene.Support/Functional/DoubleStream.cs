namespace Lucene.Support;

public class DoubleStream
{
    private readonly IEnumerable<double> enumerable;
    private bool consumed;

    public DoubleStream(IEnumerable<double> enumerable)
    {
        this.enumerable = enumerable;
    }

    private void Consume()
    {
        if (consumed)
            throw new InvalidOperationException("stream has already been operated upon or closed");
        consumed = true;
    }

    private static void SumWithCompensation(ref double sum, ref double sumCompensation, ref double simpleSum, double value)
    {
        simpleSum += value;
        double tmp = value - sumCompensation;
        double velvel = sum + tmp;
        sumCompensation = (velvel - sum) - tmp;
        sum = velvel;
    }

    private static double ComputeFinalSum(double sum, double sumCompensation, double simpleSum)
    {
        double tmp = sum + sumCompensation;
        if (double.IsNaN(tmp) && double.IsInfinity(simpleSum))
            return simpleSum;
        return tmp;
    }

    public double[] ToArray()
    {
        Consume();
        return enumerable.ToArray();
    }

    public double Sum()
    {
        Consume();
        double sum = 0.0, sumCompensation = 0.0, simpleSum = 0.0;
        foreach (double d in enumerable)
            SumWithCompensation(ref sum, ref sumCompensation, ref simpleSum, d);
        return ComputeFinalSum(sum, sumCompensation, simpleSum);
    }

    public DoubleStream Filter(Func<double, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new DoubleStream(enumerable.Where(value));
    }

    public DoubleSummaryStatistics SummaryStatistics()
    {
        Consume();
        double min = double.PositiveInfinity, max = double.NegativeInfinity, sum = 0.0, sumCompensation = 0.0, simpleSum = 0.0;
        long count = 0;
        foreach (double d in enumerable)
        {
            count++;
            max = Math.Max(d, max);
            min = Math.Min(d, min);
            SumWithCompensation(ref sum, ref sumCompensation, ref simpleSum, d);
        }

        double finalSum = ComputeFinalSum(sum, sumCompensation, simpleSum);
        return new DoubleSummaryStatistics
        {
            Average = count > 0 ? finalSum / count : 0.0,
            Max = max,
            Min = min,
            Count = count,
            Sum = finalSum
        };
    }

    public int Count()
    {
        Consume();
        return enumerable.Count();
    }

    public DoubleStream Map(Func<double, double> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new DoubleStream(enumerable.Select(value));
    }
}

public class DoubleSummaryStatistics
{
    public double Average { get; internal set; }
    public double Max { get; internal set; }
    public double Min { get; internal set; }
    public long Count { get; internal set; }
    public double Sum { get; internal set; }

    public override string ToString()
    {
        return $"{GetType().Name}{{count={Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}, sum={Sum.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}, min={Min.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}, average={Average.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}, max={Max.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}}}";
    }
}

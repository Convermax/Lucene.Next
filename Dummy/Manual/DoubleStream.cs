using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class DoubleStream
{
    private IEnumerable<double> enumerable;

    public DoubleStream(IEnumerable<double> enumerable)
    {
        this.enumerable = enumerable;
    }

    public double[] ToArray()
    {
        return enumerable.ToArray();
    }
    public double Sum()
    {
        return enumerable.Sum();
    }
    public DoubleStream Filter(Func<double, bool> value)
    {
        return new DoubleStream(enumerable.Where(value));
    }

    public DoubleSummaryStatistics SummaryStatistics()
    {
        double min = double.MaxValue, max = double.MinValue, sum = 0;
        long count = 0;
        foreach (long i in enumerable)
        {
            count++;
            max = Math.Max(i, max);
            min = Math.Min(i, min);

            sum += i;
        }

        return new DoubleSummaryStatistics
        {
            Average = ((double)sum) / count,
            Max = max,
            Min = min,
            Count = count,
            Sum = sum
        };
    }

    public int Count()
    {
        return enumerable.Count();
    }

    public DoubleStream Map(Func<double, double> value)
    {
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
}
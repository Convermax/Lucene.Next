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
        throw new NotImplementedException();
    }

    public int Count()
    {
        throw new NotImplementedException();
    }

    public DoubleStream Map(Func<double, double> value)
    {
        throw new NotImplementedException();
    }
}
public class DoubleSummaryStatistics
{
    public IComparable<double> GetAverage()
    {
        throw new NotImplementedException();
    }

    public IComparable<object> GetCount()
    {
        throw new NotImplementedException();
    }

    public IComparable<double> GetMax()
    {
        throw new NotImplementedException();
    }

    public IComparable<double> GetMin()
    {
        throw new NotImplementedException();
    }

    public IComparable<double> GetSum()
    {
        throw new NotImplementedException();
    }
}
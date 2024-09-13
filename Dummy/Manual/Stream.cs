using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Stream<T>
{
    public TOut Collect<TOut>(Func<T, T, TOut> func)
    {
        throw new NotImplementedException();
    }

    public Stream<T> Filter(Func<T, bool> value)
    {
        throw new NotImplementedException();
    }

    public void ForEachOrdered(Action<T> value)
    {
        throw new NotImplementedException();
    }

    public Stream<TOut> Map<TIn, TOut>(Func<TIn,TOut> value)
    {
        throw new NotImplementedException();
    }

    public DoubleStream MapToDouble(Func<double, double> value)
    {
        throw new NotImplementedException();
    }

    public Stream<long> MapToLong(Func<T, long> value)
    {
        throw new NotImplementedException();
    }

    public Optional<T> Max()
    {
        throw new NotImplementedException();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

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
        throw new NotImplementedException();
    }
}

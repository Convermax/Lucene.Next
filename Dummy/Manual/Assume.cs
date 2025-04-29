using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace System;

public class Assume
{
    public static void AssumeNotNull(string v, object value)
    {
        Assert.NotNull(value);
    }

    public static void AssumeTrue(bool v)
    {
        throw new NotImplementedException();
    }
}

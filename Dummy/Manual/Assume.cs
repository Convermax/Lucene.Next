using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace System;

public class Assume
{
    public static void AssumeFalse(string v1, bool v2)
    {
        Assert.False(v2, v1);
    }

    public static void AssumeNotNull(string v, object value)
    {
        Assert.NotNull(value);
    }

    public static void AssumeTrue(bool v)
    {
        Assert.True(v);
    }
}

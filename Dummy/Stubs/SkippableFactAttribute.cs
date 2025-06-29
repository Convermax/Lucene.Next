using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace System;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public class SkippableFactAttribute : FactAttribute
{
    public SkippableFactAttribute(string v = null)
    {
        Skip = v ?? "SkippableFact";
    }
}

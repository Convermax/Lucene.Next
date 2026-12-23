using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace J2N;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = false)] // like @Ignore
public class SkippableFactAttribute : FactAttribute
{
    public SkippableFactAttribute(string v = null)
    {
        Skip = v ?? "SkippableFact";
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class TimeoutSuiteAttribute : Attribute
{
    public TimeoutSuiteAttribute(int millis)
    {
    }
}

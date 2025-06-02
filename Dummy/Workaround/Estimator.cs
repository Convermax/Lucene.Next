using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;
public static class JavaLikeExceptionFilter
{
    public static bool IsBad(this Exception ex)
    {
        if (ex.GetType() == typeof(Exception))
            return false;
        switch (ex)
        {
            case ArgumentException ae:
            case NullReferenceException nr:
            case InvalidOperationException ioe:
            case System.IO.IOException io:
                return false;
        }
        return true;
    }
}


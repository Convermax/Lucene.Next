using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class ExceptionUtils
{
    public static Exception GetCause(this Exception ex)
    {
        return ex.InnerException;
    }
    public static string GetMessage(this Exception ex)
    {
        return ex.Message;
    }
}

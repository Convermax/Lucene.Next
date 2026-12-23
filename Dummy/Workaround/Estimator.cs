using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;
public static class JavaLikeExceptionFilter
{
    // Java's Error: the process is in trouble, not only the operation.
    public static bool IsBad(this Exception ex)
    {
        return ex is OutOfMemoryException or InsufficientExecutionStackException or TypeInitializationException or TypeLoadException
            or LinkageError or ServiceConfigurationError or UnknownError or IOError;
    }
}


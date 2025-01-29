using J2N.Text;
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
    public static void AddSuppressed(this Exception ex, Exception suppressed)
    {
        if (suppressed is NotImplementedException)
            throw new Exception("Suppessed",suppressed);
        throw new NotImplementedException();
    }
    public static Exception[] GetSuppressed(this Exception ex)
    {
        throw new NotImplementedException();
    }
    public static void PrintStackTrace<T>(this T ex, TextWriter stream)
        where T: Exception
    {
        throw new NotImplementedException();
    }
    public static void PrintStackTrace<T>(this T ex)
        where T : Exception
    {
        throw new NotImplementedException();
    }
    public static void InitCause(this Exception ex, Exception suppressed)
    {
        throw new NotImplementedException();
    }
}

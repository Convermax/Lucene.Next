using J2N.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class ExceptionUtils
{
    private const string CauseKey = "lucene.cause";

    public static Exception? GetCause(this Exception ex)
    {
        return ex.InnerException ?? ex.Data[CauseKey] as Exception;
    }
    public static string GetMessage(this Exception ex)
    {
        return ex.Message;
    }
    public static void AddSuppressed(this Exception ex, Exception suppressed)
    {
        if (suppressed is NotImplementedException)
            throw new Exception("Suppessed",suppressed);
        if(ex.Data["lucene"] is List<Exception> list)
        {
            list.Add(suppressed);
        }
        else
        {
            ex.Data["lucene"] = new List<Exception> { suppressed };
        }
    }
    public static Exception[] GetSuppressed(this Exception ex)
    {
        if (ex.Data["lucene"] is List<Exception> list)
        {
            return list.ToArray();
        }
        else
        {
            return new Exception[0];
        }
    }
    public static void PrintStackTrace<T>(this T ex, TextWriter stream)
        where T: Exception
    {
        stream.WriteLine(ex.ToString());
    }
    public static void PrintStackTrace<T>(this T ex)
        where T : Exception
    {
        DummySystem.@err.Print(ex.ToString());
    }
    public static void InitCause(this Exception ex, Exception cause)
    {
        if (ReferenceEquals(cause, ex))
            throw new ArgumentException("Self-causation not permitted", nameof(cause));
        if (ex.InnerException is not null || ex.Data.Contains(CauseKey))
            throw new InvalidOperationException("Can't overwrite cause");
        ex.Data[CauseKey] = cause;
    }
}

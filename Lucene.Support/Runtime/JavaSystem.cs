using System.Globalization;
using System.Runtime.CompilerServices;

namespace Lucene.Support;

public class JavaSystem
{
    public static TextWriter Err => Console.Error;
    public static TextWriter Out => Console.Out;
    static JavaSystem()
    {
    }

    public static void ClearProperty(string key)
    {
        Environment.SetEnvironmentVariable(key, null);
    }

    public static long CurrentTimeMillis()
    {
        return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    public static void Exit(int exitCode)
    {
        Environment.Exit(exitCode);
    }

    public static bool GetBoolean(string name)
    {
        return bool.TryParse(Environment.GetEnvironmentVariable(name), out var val)
            ? val
            : false;
    }

    public static string GetProperty(string name, string value)
    {
        return GetProperty(name) ?? value;
    }

    public static string GetProperty(string name)
    {
        return Environment.GetEnvironmentVariable(name) ?? (name == "java.io.tmpdir" ? Path.GetTempPath() : null);
    }

    public static int IdentityHashCode(object x)
    {
        return RuntimeHelpers.GetHashCode(x);
    }

    public static string LineSeparator()
    {
        return Environment.NewLine;
    }

    public static long NanoTime()
    {
        return System.Diagnostics.Stopwatch.GetElapsedTime(0).Ticks * TimeSpan.NanosecondsPerTick;
    }

    public static void SetErr(TextWriter writer)
    {
        Console.SetError(writer);
    }

    public static void SetOut(TextWriter writer)
    {
        Console.SetOut(writer);
    }

    public static void SetProperty(string key, string value)
    {
        Environment.SetEnvironmentVariable(key, value);
    }

    public static bool SystemPropertyAsBoolean(string name, bool value)
    {
        return Environment.GetEnvironmentVariable(name) is string val ? bool.Parse(val) : value;
    }

    public static int SystemPropertyAsInt(string name, int value)
    {
        return Environment.GetEnvironmentVariable(name) is string val ? int.Parse(val, CultureInfo.InvariantCulture) : value;
    }
}

using System.Globalization;
using System.Runtime.CompilerServices;

namespace Lucene.Support;

public class JavaSystem
{
    public static TextWriter err => Console.Error;
    public static TextWriter @out => Console.Out;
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

    public static Properties GetProperties()
    {
        return new Properties(Environment.GetEnvironmentVariables());
    }

    public static string GetProperty(string name, string value)
    {
        return GetProperty(name) ?? value;
    }

    public static string GetProperty(string name)
    {
        return Environment.GetEnvironmentVariable(name) ?? (name == "java.io.tmpdir" ? Path.GetTempPath() : null);
    }

    public static SecurityManager GetSecurityManager()
    {
        return new SecurityManager();
    }

    public static bool HasZombieThreads()
    {
        throw new NotImplementedException();
    }

    public static int IdentityHashCode(object anonymousFilterInputStream2)
    {
        return RuntimeHelpers.GetHashCode(anonymousFilterInputStream2);
    }

    public static string LineSeparator()
    {
        return Environment.NewLine;
    }

    public static long NanoTime()
    {
        return System.Diagnostics.Stopwatch.GetElapsedTime(0).Ticks * TimeSpan.NanosecondsPerTick;
    }

    public static void SetErr(TextWriter capturedSystemErr)
    {
        Console.SetError(capturedSystemErr);
    }

    public static void SetOut(TextWriter capturedSystemOut)
    {
        Console.SetOut(capturedSystemOut);
    }

    public static void SetProperty(string key, string value)
    {
        Environment.SetEnvironmentVariable(key, value);
    }

    public static string SYSPROP_ITERATIONS()
    {
        return "tests.iters";
    }

    public static string SYSPROP_TESTCLASS()
    {
        throw new NotImplementedException();
    }

    public static string SYSPROP_TESTFILTER()
    {
        throw new NotImplementedException();
    }

    public static string SYSPROP_TESTMETHOD()
    {
        throw new NotImplementedException();
    }

    public static bool SystemPropertyAsBoolean(string name, bool value)
    {
        return Environment.GetEnvironmentVariable(name) is string val ? bool.Parse(val) : value;
    }

    public static int SystemPropertyAsInt(string name, int value)
    {
        return Environment.GetEnvironmentVariable(name) is string val ? int.Parse(val, CultureInfo.InvariantCulture) : value;
    }

    public static void RunFinalization()
    {
        throw new NotImplementedException();
    }
}

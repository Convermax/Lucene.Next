
using System.Diagnostics;
using Xunit.v3;

namespace System;
public class RandomizedContext
{
    static RandomizedContext? current = null;
    private int seed;
    private Random random;
    private static List<IDisposable> toClose=new List<IDisposable>();
    private bool disposedValue;

    public RandomizedContext(int seed)
    {
        this.seed = seed;
        this.random = new Random(seed);
    }

    public static RandomizedContext Current()
    {
        if(current is null)
        {
            current = new RandomizedContext(new Random(unchecked((int)(DateTime.UtcNow.Ticks & 0xffffffff))).Next(int.MinValue, int.MaxValue));
        }
        return current;
    }

    public T CloseAtEnd<T>(T resource, LifecycleScope sUITE) where T : IDisposable
    {
        toClose.Add(resource);
        return resource;
    }

    public Random GetRandom()
    {
        return random;
    }

    public string GetRunnerSeedAsString()
    {
        return Convert.ToString(seed);
    }

    private readonly int WORKAROUND_RUNNER_CALL_DEPTH = 7;
    public Type GetTargetClass()
    {
        var stackTrace = new StackTrace();
        var types = stackTrace.GetFrames().Select(t => t.GetMethod()?.DeclaringType).ToArray();
        var frameIndex = types.Index().First(t=>t.Item == typeof(XunitTestRunnerBase<,>)).Index;
        var testFramIndex = frameIndex - WORKAROUND_RUNNER_CALL_DEPTH;
        var testType = types[testFramIndex];
        return testType;
    }


    ~RandomizedContext()
    {
        foreach(var item in toClose)
        {
            item.Dispose();
        }
    }
}
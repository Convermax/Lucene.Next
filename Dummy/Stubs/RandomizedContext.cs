
using System.Diagnostics;

namespace J2N;
public class RandomizedContext
{
    static RandomizedContext? current = null;
    private static int seed;
    private ThreadLocal<Random> random = new ThreadLocal<Random>(() => new Random(seed));
    private static List<IDisposable> toClose=new List<IDisposable>();
    private bool disposedValue;

    public RandomizedContext()
    {
    }

    public static RandomizedContext Current()
    {
        if(current is null)
        {
            seed = new Random(unchecked((int)(DateTime.UtcNow.Ticks & 0xffffffff))).Next(int.MinValue, int.MaxValue);
            current = new RandomizedContext();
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
        return random.Value;
    }

    public long GetRootSeed()
    {
        return seed;
    }

    public string GetRunnerSeedAsString()
    {
        return Convert.ToString(seed);
    }

    public Type GetTargetClass()
    {
        var stackTrace = new StackTrace();
        var types = stackTrace.GetFrames().Select(t => t.GetMethod()?.DeclaringType).Where(t=>!t?.Assembly.FullName?.StartsWith("System", StringComparison.Ordinal) ?? false).ToArray();
        var callStack = types.TakeWhile(t => !t.Assembly.FullName.StartsWith("xunit", StringComparison.Ordinal)).ToArray();
        var testType = callStack.Last();
        return testType;
    }

    public void TriggerClose()
    {
        //foreach (var item in toClose)
        //{
        //    item.Dispose();
        //}
        toClose.Clear();
        GC.Collect();
    }

    ~RandomizedContext()
    {
    }
}
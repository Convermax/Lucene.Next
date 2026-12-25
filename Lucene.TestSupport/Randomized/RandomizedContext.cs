using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace Lucene.Support;

public class RandomizedContext
{
    private static readonly object InitLock = new();
    private static readonly object CloseLock = new();
    private static RandomizedContext? current;
    private static readonly long rootSeed = ReadRootSeed();
    private long activeSeed = rootSeed;
    private long suiteSeed = rootSeed;
    private Type? targetClass;
    private readonly ThreadLocal<(long Seed, Random Rng)> random = new(() => (0, new Random(0)));
    private static readonly List<IDisposable> testToClose = new();
    private static readonly List<IDisposable> suiteToClose = new();

    public RandomizedContext()
    {
    }

    /// <summary>
    /// The library takes the seed of its hashes, the ids of the segments and, in tests, the byte order from this property. Java's runner sets it too
    /// </summary>
    [ModuleInitializer]
    internal static void PassSeedToLibrary() => Environment.SetEnvironmentVariable("tests.seed", Current().GetRunnerSeedAsString());

    private static long ReadRootSeed()
    {
        string? raw = Environment.GetEnvironmentVariable("TESTS_SEED");
        if (!string.IsNullOrWhiteSpace(raw))
        {
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed[2..];
            if (long.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hex))
                return hex;
            if (long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long dec))
                return dec;
        }
        return unchecked((long)(((ulong)(uint)System.Random.Shared.Next() << 32) | (uint)System.Random.Shared.Next()));
    }

    private static long Mix64(long z)
    {
        unchecked
        {
            ulong u = (ulong)z;
            u = (u ^ (u >> 30)) * 0xBF58476D1CE4E5B9UL;
            u = (u ^ (u >> 27)) * 0x94D049BB133111EBUL;
            u ^= u >> 31;
            return (long)u;
        }
    }

    private static long HashString(string value)
    {
        unchecked
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in value)
            {
                h ^= c;
                h *= 1099511628211UL;
            }
            return (long)h;
        }
    }

    public static RandomizedContext Current()
    {
        if (current is null)
        {
            lock (InitLock)
            {
                current ??= new RandomizedContext();
            }
        }
        return current;
    }

    public void BeginSuite(Type testClass)
    {
        targetClass = testClass;
        suiteSeed = Mix64(rootSeed ^ HashString(testClass.FullName ?? testClass.Name));
        Volatile.Write(ref activeSeed, suiteSeed);
    }

    public void BeginTest(string methodName)
    {
        Volatile.Write(ref activeSeed, Mix64(suiteSeed ^ HashString(methodName)));
    }

    public void EndSuite()
    {
        targetClass = null;
        suiteSeed = rootSeed;
        Volatile.Write(ref activeSeed, rootSeed);
    }

    public Random GetRandom()
    {
        long seed = Volatile.Read(ref activeSeed);
        var entry = random.Value;
        if (entry.Rng is null || entry.Seed != seed)
        {
            var rng = new Random(unchecked((int)(seed ^ (seed >> 32))));
            random.Value = (seed, rng);
            return rng;
        }
        return entry.Rng;
    }

    public long GetRootSeed()
    {
        return rootSeed;
    }

    public string GetRunnerSeedAsString()
    {
        return rootSeed.ToString("X16", CultureInfo.InvariantCulture);
    }

    public Type GetTargetClass()
    {
        if (targetClass is not null)
            return targetClass;
        var stackTrace = new StackTrace();
        var types = stackTrace.GetFrames()
            .Select(t => t.GetMethod()?.DeclaringType)
            .Where(t => t is not null && t.Assembly.FullName?.StartsWith("System", StringComparison.Ordinal) == false)
            .Cast<Type>()
            .ToArray();
        var callStack = types.TakeWhile(t => t.Assembly.FullName?.StartsWith("xunit", StringComparison.Ordinal) != true).ToArray();
        var testType = callStack.Last();
        return testType;
    }

    public void TriggerClose(LifecycleScope scope = LifecycleScope.Test)
    {
        IDisposable[] items;
        lock (CloseLock)
        {
            var list = scope == LifecycleScope.Test ? testToClose : suiteToClose;
            if (list.Count == 0)
                return;
            items = list.ToArray();
            list.Clear();
        }

        List<Exception>? exceptions = null;
        for (int i = items.Length - 1; i >= 0; i--)
        {
            try
            {
                items[i].Dispose();
            }
            catch (Exception ex)
            {
                exceptions ??= new List<Exception>();
                exceptions.Add(ex);
            }
        }

        if (exceptions is { Count: 1 })
            ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
        if (exceptions is { Count: > 1 })
            throw new AggregateException(exceptions);
    }

    ~RandomizedContext()
    {
    }
}

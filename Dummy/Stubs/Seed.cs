using System.Collections.Generic;
using System.Reflection;
using J2N;
using System.Globalization;

namespace System;

public class Seed
{
    private readonly long value;

    public Seed(long value)
    {
        this.value = value;
    }

    public long Value() => value;

    public override string ToString() => value.ToString("X", CultureInfo.InvariantCulture);
}

public static class SeedChain
{
    public static SeedChainResult Parse(string s)
    {
        if (long.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            return new SeedChainResult(new Seed(parsed));
        }
        return new SeedChainResult(new Seed(0));
    }

    public sealed class SeedChainResult
    {
        private readonly Seed seed;

        public SeedChainResult(Seed seed)
        {
            this.seed = seed;
        }

        public IList<Seed> Seeds() => new List<Seed> { seed };
    }
}

public static class SysProps
{
    public sealed class SysProp
    {
        public readonly string propertyKey;

        public SysProp(string propertyKey)
        {
            this.propertyKey = propertyKey;
        }
    }

    public static readonly SysProp TESTS_SEED = new SysProp("tests.seed");
}

public static class Hashing
{
    public static long Hash(string s) => s.GetHashCode(StringComparison.Ordinal);
}

public enum HierarchyTraversalMode
{
    TOP_DOWN,
    BOTTOM_UP
}

public static class AnnotationSupport
{
    public static Optional<T> FindAnnotation<T>(AnnotatedElement? element, Type annotationType)
        where T : class
    {
        return Optional<T>.Empty();
    }

    public static Optional<object> FindAnnotation(AnnotatedElement? element, Type annotationType)
    {
        return Optional<object>.Empty();
    }

    public static IList<Tag> FindRepeatableAnnotations(AnnotatedElement? element, Type annotationType)
    {
        return new List<Tag>();
    }

    public static bool IsAnnotated(MethodInfo method, Type annotationType)
    {
        return method.IsDefined(annotationType, true);
    }
}

public static class ReflectionSupport
{
    public static IList<MethodInfo> FindMethods(Type clazz, Func<MethodInfo, bool> predicate, HierarchyTraversalMode mode)
    {
        var result = new List<MethodInfo>();
        foreach (var m in clazz.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (predicate(m))
            {
                result.Add(m);
            }
        }
        return result;
    }
}

public static class ModifierSupport
{
    public static bool IsStatic(MethodInfo m) => m.IsStatic;
}

public static class MultipleFailureException
{
    public static void AssertEmpty(IList<Exception> errors)
    {
        if (errors.Count == 1)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[0]).Throw();
        }
        if (errors.Count > 1)
        {
            throw new AggregateException(errors);
        }
    }
}

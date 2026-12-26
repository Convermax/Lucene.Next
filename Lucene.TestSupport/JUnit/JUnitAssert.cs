using Xunit;

namespace Lucene.Support;

public class JUnitAssert
{
    public static void AssertEquals<T>(IComparable<T> a, T b)
        where T : class
    {
        if (a is null && b is null)
            return;
        if (a is null || b is null)
            Assert.Fail();
        Assert.True(a.CompareTo(b) == 0);
    }

    public static void AssertEquals<T>(IComparable<T> a, T b, T dummy = default)
        where T : struct
    {
        if (a is null)
            Assert.Fail();
        Assert.True(a.CompareTo(b) == 0);
    }

    public static void AssertEquals<T>(IEquatable<T> a, T b, IEquatable<T>? dummy = default)
        where T : class
    {
        if (a is null && b is null)
            return;
        if (a is null || b is null)
            Assert.Fail();
        Assert.True(a.Equals(b));
    }

    public static void AssertEquals(string a, string b)
    {
        Assert.Equal(a, b);
    }

    public static void AssertEquals(FileSystemInfo a, FileSystemInfo b)
    {
        Assert.Equal(a.FullName, b.FullName);
    }
    // A boxed long never equals the J2N number of the same value, in Java both are a Long.
    private static object Plain(object value) => value switch
    {
        Long number => number.LongValue,
        _ => value,
    };

    public static void AssertEquals(object a, object b)
    {
        if (a is null && b is null)
            return;
        if (a is null || b is null)
            Assert.Fail();
        Assert.True(Plain(a).Equals(Plain(b)), $"Equality failed for {a} and {b}");
    }

    public static void AssertEquals<T>(IList<T> a, IList<T> b)
        where T : struct
    {
        Assert.Equal(a.Count, b.Count);
        for (var i = 0; i < a.Count; i++)
        {
            Assert.True(a[i].Equals(b[i]));
        }
    }

    public static void AssertEquals<T>(HashSet<T> a, HashSet<T> b)
        where T : struct
    {
        Assert.True(a.SetEquals(b));
    }

    public static void AssertEquals<T>(ICollection<T> a, ICollection<T> b)
        where T : class
    {
        Assert.Equal(a.Count, b.Count);
        var alist = a.ToList();
        var blist = b.ToList();
        for (var i = 0; i < a.Count; i++)
        {
            Assert.True(SameValue(alist[i], blist[i]));
        }
    }

    public static void AssertEquals<TK, TV>(IReadOnlyDictionary<TK, TV> a, IReadOnlyDictionary<TK, TV> b)
    {
        Assert.Equal(a.Count, b.Count);
        Assert.Empty(a.Keys.Except(b.Keys));

        foreach (var key in a.Keys)
        {
            Assert.True(SameValue(a[key], b[key]), $"{key}");
        }
    }

    public static void AssertEquals<TK, TV>(IDictionary<TK, TV> a, IDictionary<TK, TV> b, IDictionary<TK, TV>? dummy = default)
    {
        Assert.Equal(a.Count, b.Count);
        Assert.Empty(a.Keys.Except(b.Keys));
        foreach (var key in a.Keys)
        {
            Assert.True(SameValue(a[key], b[key]), $"{key}");
        }
    }
    // Java's lists are equal when what they hold is.
    private static bool SameValue(object? a, object? b) => Equals(a, b)
        || a is System.Collections.IList and not Array && b is System.Collections.IList and not Array && ((System.Collections.IList)a).Cast<object>().SequenceEqual(((System.Collections.IList)b).Cast<object>());
    public static void AssertEquals<T>(ISet<T> a, ISet<T> b)
        where T : class
    {
        Assert.True(a.SetEquals(b));
    }

    public static void AssertEquals<T>(T a, T b)
        where T : struct
    {
        Assert.Equal<T>(a, b);
    }

    private static void WithMessage(string? message, Action check)
    {
        if (string.IsNullOrEmpty(message))
        {
            check();
            return;
        }
        try
        {
            check();
        }
        catch (Xunit.Sdk.XunitException ex)
        {
            throw new AssertionFailedError($"{message}\n{ex.Message}", ex);
        }
    }

    public static void AssertSame<T>(string? message, T a, T b)
        where T : class
    {
        WithMessage(message, () => Assert.Same(a, b));
    }

    public static void AssertSame<T>(Nullable<T> a, Nullable<T> b, T dummy = default)
        where T : struct
    {
        Assert.Equal(a, b);
    }

    public static void AssertSame<T>(T a, T b, T dummy = default)
        where T : struct
    {
        Assert.Equal(a, b);
    }

    public static void AssertSame<T>(T a, T b)
        where T : class
    {
        Assert.Same(a, b);
    }

    public static void AssertEquals(Long a, Long b)
    {
        Assert.Equal(a, b);
    }

    public static void AssertNotSame<T>(T a, T b)
        where T : class
    {
        Assert.NotSame(a, b);
    }

    public static void AssertNotSame<T>(T a, T b, T dummy = default)
        where T : struct
    {
        Assert.NotEqual(a, b);
    }

    public static void AssertNotSame<T>(string? message, T a, T b)
        where T : class
    {
        WithMessage(message, () => Assert.NotSame(a, b));
    }

    public static void AssertNotSame<T>(string? message, T a, T b, T dummy = default)
        where T : struct
    {
        WithMessage(message, () => Assert.NotEqual(a, b));
    }

    public static void AssertEquals<T>(string? message, T a, T b)
    {
        if (a is System.Collections.IEnumerable and not string && !IsCollection(a))
            Assert.True(Equals(a, b), $"{message}: {a} and {b}");
        else
            WithMessage(message, () => Assert.Equal(a, b));
    }

    public static void AssertEquals(ListUtils.Nothing a, System.Collections.IEnumerable b) => AssertEquals((string?)null, a, b);
    public static void AssertEquals(string? message, ListUtils.Nothing a, System.Collections.IEnumerable b)
    {
        Assert.False(b is null || b.GetEnumerator().MoveNext(), message);
    }

    public static void AssertEquals<T>(string message, ISet<T> a, ISet<T> b)
        where T : struct
    {
        Assert.True(a.SetEquals(b), message);
    }

    public static void AssertEquals(string? message, int a, int b)
    {
        if (a != b) // some tests compare millions, and xUnit takes its time
            AssertEquals<int>(message, a, b);
    }

    public static void AssertEquals(string? message, float a, float b, float precision)
    {
        if (FloatUtils.Compare(a, b) == 0)
            return;
        WithMessage(message, () =>
        {
            if (precision < 0)
                Assert.Equal(a, b);
            else
                Assert.Equal(a, b, precision);
        });
    }

    public static void AssertEquals(string? message, double a, double b, double precision)
    {
        if (DoubleUtils.Compare(a, b) == 0)
            return;
        WithMessage(message, () =>
        {
            if (precision < 0)
                Assert.Equal(a, b);
            else
                Assert.Equal(a, b, precision);
        });
    }

    public static void AssertEquals(float a, float b, float precision)
    {
        if (FloatUtils.Compare(a, b) == 0)
            return;
        if (precision < 0)
            Assert.Equal(a, b);
        else
            Assert.Equal(a, b, precision);
    }

    public static void AssertEquals(float a, float? b, float precision)
    {
        if (b is null)
            Assert.Fail();
        AssertEquals(a, b.Value, precision);
    }

    public static void AssertEquals(int a, int b, int precision)
    {
        Assert.True(Math.Abs(a - b) <= precision);
    }

    public static void AssertEquals(double a, double b, double precision)
    {
        if (DoubleUtils.Compare(a, b) == 0)
            return;
        if (precision < 0)
            Assert.Equal(a, b);
        else
            Assert.Equal(a, b, precision);
    }

    public static void AssertNotEquals<T>(T a, T b)
    {
        AssertNotEquals("values are equal", a, b);
    }

    // JUnit asks equals(), so arrays differ unless they are the same one, and a query decides itself.
    // xUnit compares whatever can be enumerated by its elements, which is right for collections only.
    public static void AssertNotEquals<T>(string? message, T a, T b)
    {
        if (IsCollection(a) && a is not Array)
            WithMessage(message, () => Assert.NotEqual(a, b));
        else
            Assert.False(Equals(a, b), $"{message}: {a}");
    }

    private static bool IsCollection(object? value)
    {
        return value != null && value.GetType().GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICollection<>));
    }

    public static void AssertArrayEquals<T>(T[] a, T[] b)
    {
        if (ReferenceEquals(a, b))
            return;
        if (a is not null && b is not null && a.Length == b.Length)
        {
            bool equal = (a, b) switch
            {
                (byte[] x, byte[] y) => x.AsSpan().SequenceEqual(y),
                (sbyte[] x, sbyte[] y) => x.AsSpan().SequenceEqual(y),
                (short[] x, short[] y) => x.AsSpan().SequenceEqual(y),
                (ushort[] x, ushort[] y) => x.AsSpan().SequenceEqual(y),
                (int[] x, int[] y) => x.AsSpan().SequenceEqual(y),
                (uint[] x, uint[] y) => x.AsSpan().SequenceEqual(y),
                (long[] x, long[] y) => x.AsSpan().SequenceEqual(y),
                (ulong[] x, ulong[] y) => x.AsSpan().SequenceEqual(y),
                (char[] x, char[] y) => x.AsSpan().SequenceEqual(y),
                _ => false,
            };
            if (equal)
                return;
        }
        Assert.Equal(a, b);
    }

    public static void AssertArrayEquals(Array a, Array b)
    {
        Assert.Equal(a, b);
    }

    public static void AssertArrayEquals(float[] a, float[] b, float precision)
    {
        Assert.Equal(a.Length, b.Length);
        for (var i = 0; i < a.Length; i++)
        {
            Assert.Equal(a[i], b[i], precision);
        }
    }

    public static void AssertArrayEquals(double[] a, double[] b, double precision)
    {
        Assert.Equal(a.Length, b.Length);
        for (var i = 0; i < a.Length; i++)
        {
            Assert.Equal(a[i], b[i], precision);
        }
    }

    public static void AssertArrayEquals<T>(string? message, T[] a, T[] b)
        where T : IComparable<T>
    {
        WithMessage(message, () =>
        {
            Assert.Equal(a.Length, b.Length);
            for (var i = 0; i < a.Length; i++)
            {
                Assert.Equal(0, a[i].CompareTo(b[i]));
            }
        });
    }

    public static void AssertArrayEquals(string? message, float[] a, float[] b, float precision)
    {
        WithMessage(message, () =>
        {
            Assert.Equal(a.Length, b.Length);
            for (var i = 0; i < a.Length; i++)
            {
                Assert.Equal(a[i], b[i], precision);
            }
        });
    }

    public static void AssertNull<T>(T a)
    {
        Assert.Null(a);
    }

    public static void AssertFalse(bool a)
    {
        Assert.False(a);
    }

    public static void AssertTrue(bool a)
    {
        Assert.True(a);
    }

    public static void AssertNull<T>(string? message, T a)
    {
        WithMessage(message, () => Assert.Null(a));
    }

    public static void AssertNotNull<T>(T a)
    {
        Assert.NotNull(a);
    }

    public static void AssertNotNull<T>(string? message, T a)
    {
        WithMessage(message, () => Assert.NotNull(a));
    }

    public static void AssertFalse(string? message, bool a)
    {
        Assert.False(a, message);
    }

    public static void AssertTrue(string message, bool a)
    {
        Assert.True(a, message);
    }

    public static void AssertThrows(Type type, Action cb)
    {
        Assert.Throws(type, cb);
    }

    public static T AssertThrows<T>(Type type, Action cb)
        where T : Exception
    {
        return Assert.Throws<T>(cb);
    }

    public static void AssertThrows(string? description, Type type, Action cb)
    {
        WithMessage(description, () => Assert.Throws(type, cb));
    }

    public static void Fail()
    {
        Assert.Fail();
    }

    public static void Fail(string reason)
    {
        Assert.Fail(reason);
    }

    public static void AssertArrayEquals(string? descrption, Array fields1, Array fields2)
    {
        WithMessage(descrption, () => Assert.Equal(fields1, fields2));
    }
}

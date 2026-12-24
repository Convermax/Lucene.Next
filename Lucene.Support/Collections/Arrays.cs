using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Lucene.Support;

public class Arrays
{
    public static bool Equals(float[] a, float[] b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;
        var ia = MemoryMarshal.Cast<float, int>(a);
        var ib = MemoryMarshal.Cast<float, int>(b);
        int i = ia.CommonPrefixLength(ib);
        if (i == ia.Length)
            return true;
        for (; i < a.Length; i++)
        {
            if (FloatUtils.FloatToIntBits(a[i]) != FloatUtils.FloatToIntBits(b[i]))
                return false;
        }
        return true;
    }

    public static bool Equals(double[] a, double[] b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;
        var ia = MemoryMarshal.Cast<double, long>(a);
        var ib = MemoryMarshal.Cast<double, long>(b);
        int i = ia.CommonPrefixLength(ib);
        if (i == ia.Length)
            return true;
        for (; i < a.Length; i++)
        {
            if (DoubleUtils.DoubleToInt64Bits(a[i]) != DoubleUtils.DoubleToInt64Bits(b[i]))
                return false;
        }
        return true;
    }

    public static bool Equals<T>(T[] a, T[] b)
        where T : unmanaged, IEquatable<T>?
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null)
            return false;

        return ((ReadOnlySpan<T>)a).SequenceEqual(b);
    }

    public static bool Equals(string[] a, string[] b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null)
            return false;

        return Enumerable.SequenceEqual(a, b);
    }

    public static bool Equals<T>(T[] a, T[] b, T? dummy = default(T))
        where T : class, IEquatable<object>
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;

        for (var i = 0; i < a.Length; i++)
        {
            if (!Objects.Equals(a[i]!, b[i]!))
                return false;
        }

        return true;
    }

    public static bool Equals<T>(T[] a, T[] b, Func<T, T, bool> compare)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;

        for (var i = 0; i < a.Length; i++)
        {
            if (!compare(a[i], b[i]))
                return false;
        }

        return true;
    }

    public static T[] AsArray<T>(params T[] args)
    {
        return args;
    }

    public static T[] CopyOf<T>(T[] original, int newLength)
    {
        if (newLength < 0)
            throw new ArgumentOutOfRangeException(nameof(newLength));
        var copy = new T[newLength];
        Array.Copy(original, 0, copy, 0, Math.Min(original.Length, newLength));
        return copy;
    }

    public static List<T> AsList<T>(params T[] items)
    {
        return items.ToList();
    }

    public static int BinarySearch<T>(T[] docs, int resultIndex, int length, T upper)
    {
        CheckRange(docs.Length, resultIndex, length);
        return Array.BinarySearch(docs, resultIndex, length - resultIndex, upper, Comparator.Natural<T>());
    }

    public static int BinarySearch<T>(T[] docs, T val, IComparer<T> comparer)
    {
        return Array.BinarySearch(docs, val, comparer);
    }

    public static int BinarySearch<T>(T[] docs, T v)
    {
        return Array.BinarySearch(docs, v, Comparator.Natural<T>());
    }

    public static int Compare<T>(T[] a, int aFromIndex, int aToIndex, T[] b, int bFromIndex, int bToIndex)
        where T : struct, IComparable<T>
    {
        if (a is null || b is null)
            throw new NullReferenceException();
        CheckRange(a.Length, aFromIndex, aToIndex);
        CheckRange(b.Length, bFromIndex, bToIndex);
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int length = Math.Min(aLength, bLength);
        var comparer = Comparator.Natural<T>();
        for (int i = 0; i < length; i++)
        {
            T oa = a[aFromIndex++];
            T ob = b[bFromIndex++];
            if (typeof(T) == typeof(double) || typeof(T) == typeof(float))
            {
                int v = comparer.Compare(oa, ob);
                if (v != 0)
                {
                    return v;
                }
            }
            else if (!oa.Equals(ob))
            {
                int v = oa.CompareTo(ob);
                if (v != 0)
                {
                    return v;
                }
            }
        }

        return aLength - bLength;
    }

    public static int CompareUnsigned(byte[] a, int aFromIndex, int aToIndex,
                                      byte[] b, int bFromIndex, int bToIndex)
    {
        if (a is null || b is null)
            throw new NullReferenceException();
        CheckRange(a.Length, aFromIndex, aToIndex);
        CheckRange(b.Length, bFromIndex, bToIndex);
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int i = Mismatch(a, aFromIndex, b, bFromIndex, Math.Min(aLength, bLength));
        if (i >= 0)
        {
            return a[aFromIndex + i].CompareTo(b[bFromIndex + i]);
        }

        return aLength - bLength;
    }

    public static bool Equals<T>(T[] ints1, int offset1, int v1, T[] ints2, int offset2, int length)
        where T : struct, IComparable<T>
    {
        return Compare<T>(ints1, offset1, v1, ints2, offset2, length) == 0;
    }

    public static void Fill<T>(T[] values, int off, int length, T v)
    {
        CheckRange(values.Length, off, length);
        Array.Fill(values, v, off, length - off);
    }

    public static void Fill<T>(T[] visited, T v)
    {
        Array.Fill(visited, v);
    }

    public static int GetHashCode<T>(T[] array)
    {
        if (array is null)
            return 0;
        int hc = 1;
        if (typeof(T) == typeof(float))
        {
            foreach (float val in (float[])(object)array)
                hc = unchecked(31 * hc + FloatUtils.FloatToIntBits(val));
            return hc;
        }
        if (typeof(T) == typeof(double))
        {
            foreach (double val in (double[])(object)array)
            {
                long bits = DoubleUtils.DoubleToInt64Bits(val);
                hc = unchecked(31 * hc + (int)(bits ^ (bits >>> 32)));
            }
            return hc;
        }
        if (typeof(T) == typeof(long))
        {
            foreach (long val in (long[])(object)array)
                hc = unchecked(31 * hc + (int)(val ^ (val >>> 32)));
            return hc;
        }
        if (typeof(T) == typeof(bool))
        {
            foreach (bool val in (bool[])(object)array)
                hc = unchecked(31 * hc + (val ? 1231 : 1237));
            return hc;
        }
        foreach (T val in array)
        {
            hc = unchecked(31 * hc + (val is null ? 0 : val.GetHashCode()));
        }
        return hc;
    }

    public static int Mismatch<T>(T[] a, int aFromIndex, int aToIndex,
                               T[] b, int bFromIndex, int bToIndex)
        where T : IEquatable<T>
    {
        if (a is null || b is null)
            throw new NullReferenceException();
        CheckRange(a.Length, aFromIndex, aToIndex);
        CheckRange(b.Length, bFromIndex, bToIndex);
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int length = Math.Min(aLength, bLength);
        int i = Mismatch(a, aFromIndex, b, bFromIndex, length);
        return (i < 0 && aLength != bLength) ? length : i;
    }

    public static int Mismatch<T>(T[] a, int aFromIndex,
                               T[] b, int bFromIndex,
                               int length)
        where T : IEquatable<T>
    {
        if (typeof(T) == typeof(byte))
        {
            var sa = ((byte[])(object)a).AsSpan(aFromIndex, length);
            var sb = ((byte[])(object)b).AsSpan(bFromIndex, length);
            int idx = sa.CommonPrefixLength(sb);
            return idx == length ? -1 : idx;
        }
        if (typeof(T) == typeof(float))
        {
            var fa = (float[])(object)a;
            var fb = (float[])(object)b;
            for (int i = 0; i < length; i++)
            {
                if (FloatUtils.FloatToIntBits(fa[aFromIndex + i]) != FloatUtils.FloatToIntBits(fb[bFromIndex + i]))
                    return i;
            }
            return -1;
        }
        if (typeof(T) == typeof(double))
        {
            var da = (double[])(object)a;
            var db = (double[])(object)b;
            for (int i = 0; i < length; i++)
            {
                if (DoubleUtils.DoubleToInt64Bits(da[aFromIndex + i]) != DoubleUtils.DoubleToInt64Bits(db[bFromIndex + i]))
                    return i;
            }
            return -1;
        }
        var eq = EqualityComparer<T>.Default;
        for (int i = 0; i < length; i++)
        {
            if (!eq.Equals(a[aFromIndex + i], b[bFromIndex + i]))
                return i;
        }
        return -1;
    }

    public static int Mismatch(byte[] a, byte[] b)
    {
        if (a is null || b is null)
            throw new NullReferenceException();
        if (ReferenceEquals(a, b))
            return -1;
        int idx = a.AsSpan().CommonPrefixLength(b);
        int minLen = Math.Min(a.Length, b.Length);
        return idx < minLen ? idx : (a.Length != b.Length ? minLen : -1);
    }

    public static void SetAll<T>(T[] friendsCopy, Func<int, T> value)
    {
        for (int i = 0; i < friendsCopy.Length; i++)
        {
            friendsCopy[i] = value(i);
        }
    }

    public static void Sort<T>(T[] array)
    {
        Sort(array, 0, array.Length);
    }

    public static void Sort<T>(T[] array, int from, int to)
    {
        CheckRange(array.Length, from, to);
        // equal whole numbers cannot be told apart, so any sort does for them
        if (typeof(T) == typeof(int) || typeof(T) == typeof(long) || typeof(T) == typeof(char) || typeof(T) == typeof(short) || typeof(T) == typeof(byte))
            Array.Sort(array, from, to - from);
        else
            Sort(array, from, to, Comparator.Natural<T>());
    }

    public static void Sort<T>(T[] array, IComparer<T> comparer)
    {
        Sort(array, 0, array.Length, comparer);
    }

    /// <summary>
    /// Java's sort of objects leaves equal ones in their order, Array.Sort does not. It also wraps what a comparer throws
    /// </summary>
    public static void Sort<T>(T[] array, int from, int to, IComparer<T>? comparer)
    {
        CheckRange(array.Length, from, to);
        comparer ??= Comparator.Natural<T>();
        T[] copy = new T[to - from];
        Array.Copy(array, from, copy, 0, copy.Length);
        MergeSort(copy, 0, array, from, copy.Length, comparer);
    }

    // sorts length elements of target; source holds the same ones and is overwritten
    private static void MergeSort<T>(T[] source, int sourceStart, T[] target, int targetStart, int length, IComparer<T> comparer)
    {
        if (length < 7)
        {
            for (int i = targetStart + 1; i < targetStart + length; i++)
            {
                T item = target[i];
                int at = i;
                for (; at > targetStart && comparer.Compare(target[at - 1], item) > 0; at--)
                    target[at] = target[at - 1];
                target[at] = item;
            }

            return;
        }

        int half = length / 2;
        MergeSort(target, targetStart, source, sourceStart, half, comparer);
        MergeSort(target, targetStart + half, source, sourceStart + half, length - half, comparer);
        int left = sourceStart, middle = sourceStart + half, right = middle, end = sourceStart + length;
        if (comparer.Compare(source[middle - 1], source[middle]) <= 0)
        {
            Array.Copy(source, sourceStart, target, targetStart, length);
            return;
        }

        for (int i = targetStart; i < targetStart + length; i++)
            target[i] = right >= end || left < middle && comparer.Compare(source[left], source[right]) <= 0 ? source[left++] : source[right++];
    }

    public static LongStream Stream(long[] parentSplits)
    {
        return new LongStream(parentSplits);
    }

    public static Stream<T> Stream<T>(IEnumerable<T> parentSplits)
    {
        return new Stream<T>(parentSplits);
    }

    public static IntStream Stream(IEnumerable<int> enumerable)
    {
        return new IntStream(enumerable);
    }

    public static DoubleStream Stream(IEnumerable<double> enumerable)
    {
        return new DoubleStream(enumerable);
    }

    public static IntStream Stream(int[] buffer, int v1, int v2)
    {
        Objects.CheckFromToIndex(v1, v2, buffer.Length);
        return new IntStream(buffer.Skip(v1).Take(v2 - v1));
    }

    public static LongStream Stream(long[] buffer, int v1, int v2)
    {
        Objects.CheckFromToIndex(v1, v2, buffer.Length);
        return new LongStream(buffer.Skip(v1).Take(v2 - v1));
    }

    public static string? ToString<T>(T[]? max)
    {
        return max is null ? "null" : "[" + string.Join(", ", max.Select(v => JavaText.Format(v))) + "]";
    }

    public static string? ToString(Array arr)
    {
        return arr is null ? "null" : "[" + string.Join(", ", arr.Cast<object>().Select(JavaText.Format)) + "]";
    }

    public static bool DeepEquals(float[][] queryVector1, float[][] queryVector2)
    {
        if (ReferenceEquals(queryVector1, queryVector2))
            return true;
        if (queryVector1 is null || queryVector2 is null || queryVector1.Length != queryVector2.Length)
            return false;
        for (var i = 0; i < queryVector1.Length; i++)
        {
            float[] a = queryVector1[i], b = queryVector2[i];
            if (ReferenceEquals(a, b))
                continue;
            if (a is null || b is null || a.Length != b.Length)
                return false;
            for (var j = 0; j < a.Length; j++)
            {
                if (FloatUtils.FloatToIntBits(a[j]) != FloatUtils.FloatToIntBits(b[j]))
                    return false;
            }
        }
        return true;
    }

    public static string DeepToString(float[][] queryVector)
    {
        return queryVector is null ? "null" : "[" + string.Join(", ", queryVector.Select(vector => ToString((Array)vector))) + "]";
    }

    public static string FormatHex(byte[] id)
    {
        return Convert.ToHexString(id).ToLowerInvariant();
    }

    public static int DeepHashCode(float[][] queryVector)
    {
        if (queryVector is null)
            return 0;
        var result = 1;
        foreach (var vector in queryVector)
        {
            var hash = 0;
            if (vector is not null)
            {
                hash = 1;
                foreach (var value in vector)
                {
                    hash = unchecked(31 * hash + FloatUtils.FloatToIntBits(value));
                }
            }
            result = unchecked(31 * result + hash);
        }
        return result;
    }

    private static void CheckRange(int arrayLength, int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex > toIndex || toIndex > arrayLength)
            ThrowRange(fromIndex, toIndex);
    }

    // Apart from the check: for a composed text .NET clears a piece of the stack at every call, also when nothing is thrown
    [DoesNotReturn]
    private static void ThrowRange(int fromIndex, int toIndex)
    {
        if (fromIndex > toIndex)
            throw new ArgumentException($"fromIndex({fromIndex}) > toIndex({toIndex})");
        if (fromIndex < 0)
            throw new IndexOutOfRangeException($"fromIndex({fromIndex})");
        throw new IndexOutOfRangeException($"toIndex({toIndex})");
    }
}

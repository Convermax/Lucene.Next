using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummyArrays
{
    public static T[] AsArray<T>(params T[] args)
    {
        return args;
    }

    public static List<T> AsList<T>(params T[] items)
    {
        return items.ToList();
    }

    public static int BinarySearch<T>(T[] docs, int resultIndex, int length, T upper)
    {
        throw new NotImplementedException();
    }

    public static int BinarySearch<T>(T[] docs, T val, IComparer<T> comparer)
    {
        throw new NotImplementedException();
    }
    public static int BinarySearch<T>(T[] docs, T v)
    {
        throw new NotImplementedException();
    }

    public static int Compare<T>(T[] ints1, int offset1, int v1, T[] ints2, int offset2, int v2)
    {
        throw new NotImplementedException();
    }

    public static int CompareUnsigned<T>(T[] bytes, int v1, int v2, T[] minPackedValue, int startOffset, int endOffset)
    {
        throw new NotImplementedException();
    }

    public static bool Equals<T>(T[] ints1, int offset1, int v1, T[] ints2, int offset2, int v2)
    {
        throw new NotImplementedException();
    }

    public static void Fill<T>(T[] values, int off, int length, T v)
    {
        throw new NotImplementedException();
    }

    public static void Fill<T>(T[] visited, T v)
    {
        Array.Fill(visited, v);
    }

    public static int GetHashCode<T>(T[] holes)
    {
        throw new NotImplementedException();
    }

    public static int Mismatch<T>(T[] a, int aOffset, int v1, T[] b, int bOffset, int v2)
    {
        throw new NotImplementedException();
    }

    public static int Mismatch(byte[] packedValue, byte[] previous)
    {
        throw new NotImplementedException();
    }

    public static void SetAll<T>(T[] friendsCopy, Func<int, T> value)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] scoreDocs, IComparer<T> value)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] points)
    {
        Array.Sort(points);
    }

    public static void Sort<T>(T[] currentDoc, int v, int ordCount)
    {
        throw new NotImplementedException();
    }

    public static LongStream Stream(long[] parentSplits)
    {
        throw new NotImplementedException();
    }

    public static Stream<T> Stream<T>(IEnumerable<T> parentSplits)
    {
        return new System.Stream<T>(parentSplits);
    }
    public static IntStream Stream(IEnumerable<int> enumerable)
    {
        return new System.IntStream(enumerable);
    }

    public static IntStream Stream(int[] buffer, int v1, int v2)
    {
        throw new NotImplementedException();
    }

    public static LongStream Stream(long[] buffer, int v1, int v2)
    {
        throw new NotImplementedException();
    }

    public static string? ToString<T>(T[] max)
    {
        throw new NotImplementedException();
    }
    public static string? ToString(Array arr)
    {
        throw new NotImplementedException();
    }
}


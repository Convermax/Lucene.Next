using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummyArrays
{
    public static Collections.ObjectModel.Collection<T> AsList<T>(params T[] subQueries)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static int GetHashCode<T>(T[] holes)
    {
        throw new NotImplementedException();
    }

    public static int Mismatch<T>(T[] a, int aOffset, int v1, T[] b, int bOffset, int v2)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] scoreDocs, IComparer<T> value)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] points)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] currentDoc, int v, int ordCount)
    {
        throw new NotImplementedException();
    }

    public static LongStream Stream(long[] parentSplits)
    {
        throw new NotImplementedException();
    }

    public static Stream<T> Stream<T>(T[] parentSplits)
    {
        throw new NotImplementedException();
    }
    public static IntStream Stream(int[] parentSplits)
    {
        throw new NotImplementedException();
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
}


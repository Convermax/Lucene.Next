using CSharpTest.Net.Collections;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace J2N;

public class DummyArrays
{
    public static bool Equals<T>(T[] a, T[] b)
    {
        return Enumerable.SequenceEqual(a, b);
    }
    public static bool Equals<T>(T[][] a, T[][] b)
    {
        if (a.Length != b.Length)
            return false;
        for(var i = 0; i < a.Length; i++)
        {
            if (!Enumerable.SequenceEqual(a[i], b[i]))
                return false;
        }

        return true;
    }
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
        return Array.BinarySearch(docs, resultIndex, length - resultIndex, upper);
    }

    public static int BinarySearch<T>(T[] docs, T val, IComparer<T> comparer)
    {
        return Array.BinarySearch(docs, val, comparer);
    }
    public static int BinarySearch<T>(T[] docs, T v)
    {
        return Array.BinarySearch(docs, v);
    }

    public static int Compare<T>(T[] a, int aFromIndex, int aToIndex, T[] b, int bFromIndex, int bToIndex)
        where T: struct, IComparable<T>
    {
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int length = Math.Min(aLength, bLength);
        for (int i = 0; i < length; i++)
        {
            T oa = a[aFromIndex++];
            T ob = b[bFromIndex++];
            if (!oa.Equals(ob))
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
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int i = Mismatch(a, aFromIndex,
                                       b, bFromIndex,
                                       Math.Min(aLength, bLength));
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
        Array.Fill(values, v, off, length - off);
    }

    public static void Fill<T>(T[] visited, T v)
    {
        Array.Fill(visited, v);
    }

    public static int GetHashCode<T>(T[] array)
        where T: notnull
    {
        int hc = array.Length;
        foreach (T val in array)
        {
            hc = unchecked(hc * 314159 + val.GetHashCode());
        }
        return hc;
    }

    public static int Mismatch<T>(T[] a, int aFromIndex, int aToIndex,
                               T[] b, int bFromIndex, int bToIndex)
        where T : IEquatable<T>
    {
        int aLength = aToIndex - aFromIndex;
        int bLength = bToIndex - bFromIndex;
        int length = Math.Min(aLength, bLength);
        int i = Mismatch(a, aFromIndex,
                                       b, bFromIndex,
                                       length);
        return (i < 0 && aLength != bLength) ? length : i;

    }
    public static int Mismatch<T>(T[] a, int aFromIndex,
                               T[] b, int bFromIndex,
                               int length)
        where T:IEquatable<T>
    {
        int i = 0;
        for (; i < length; i++)
        {
            if (!a[aFromIndex + i].Equals(b[bFromIndex + i]))
                return i;
        }
        return -1;
    }

    public static int Mismatch(byte[] a, byte[] b)
    {
        int length = Math.Min(a.Length, b.Length);
        if (a == b)
            return -1;

        int i = Mismatch(a,0, b, 0, length);
        return (i < 0 && a.Length != b.Length) ? length : i;
    }

    public static void SetAll<T>(T[] friendsCopy, Func<int, T> value)
    {
        for (int i = 0; i < friendsCopy.Length; i++)
        {
            friendsCopy[i] = value(i);
        }
    }

    public static void Sort<T>(T[] scoreDocs, IComparer<T> value)
    {
        MergeSort.Sort(scoreDocs, value);
    }

    public static void Sort<T>(T[] points)
    {
        MergeSort.Sort(points);
    }

    public static void Sort<T>(T[] currentDoc, int from, int to)
    {
        MergeSort.Sort(currentDoc, from, to - from, Comparer<T>.Default);
    }

    public static LongStream Stream(long[] parentSplits)
    {
        return new LongStream(parentSplits);
    }

    public static Stream<T> Stream<T>(IEnumerable<T> parentSplits)
    {
        return new System.Stream<T>(parentSplits);
    }
    public static IntStream Stream(IEnumerable<int> enumerable)
    {
        return new System.IntStream(enumerable);
    }

    public static DoubleStream Stream(IEnumerable<double> enumerable)
    {
        return new DoubleStream(enumerable);
    }

    public static IntStream Stream(int[] buffer, int v1, int v2)
    {
        return new IntStream(buffer.Skip(v1).Take(v2));
    }

    public static LongStream Stream(long[] buffer, int v1, int v2)
    {
        return new LongStream(buffer.Skip(v1).Take(v2));
    }

    public static string? ToString<T>(T[] max)
    {
        return $"[{string.Join(',', max.Select(v=>Convert.ToString(v)))}]";
    }
    public static string? ToString(Array arr)
    {
        throw new NotImplementedException();
    }

    public static void Sort<T>(T[] innerTerms, int v, int innerTermCount, IComparer<T> comparer)
    {
        Array.Sort(innerTerms, v, innerTermCount, comparer);
    }
}


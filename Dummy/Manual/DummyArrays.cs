using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;

public class DummyArrays
{
    public static bool Equals<T>(T[] a, T[] b)
    {
        return Enumerable.SequenceEqual(a, b);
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
        throw new NotImplementedException();
    }

    public static int BinarySearch<T>(T[] docs, T val, IComparer<T> comparer)
    {
        throw new NotImplementedException();
    }
    public static int BinarySearch<T>(T[] docs, T v)
    {
        return Array.BinarySearch(docs, v);
    }

    public static int Compare<T>(T[] a, int aFromIndex, int aToIndex, T[] b, int bFromIndex, int bToIndex)
        where T: IComparable<T>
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
                if (oa == null || ob == null)
                    return oa == null ? -1 : 1;
                int v = oa.CompareTo(ob);
                if (v != 0)
                {
                    return v;
                }
            }
        }

        return aLength - bLength;
    }

    public static int CompareUnsigned(byte[] bytes, int v1, int v2, byte[] minPackedValue, int startOffset, int endOffset)
    {
        var minLen = Math.Min(v2 - v1, endOffset - startOffset);
        int i = bytes.Skip(v1).Take(minLen).Zip(minPackedValue.Skip(startOffset).Take(minLen), (l, r) => l == r)
            .Index()
            .Where(v => !v.Item)
            .Select(v => v.Index)
            .FirstOrDefault(-1);

        if (i >= 0)
        {
            return bytes[v1 + i].CompareTo( minPackedValue[startOffset + i]);
        }

        return (v2 - v1) - (endOffset - startOffset);
    }

    public static bool Equals<T>(T[] ints1, int offset1, int v1, T[] ints2, int offset2, int length)
        where T : IComparable<T>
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
        Array.Sort(scoreDocs, value);
    }

    public static void Sort<T>(T[] points)
    {
        Array.Sort(points);
    }

    public static void Sort<T>(T[] currentDoc, int from, int to)
    {
        Array.Sort(currentDoc, from, to - from);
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
        return string.Join(',', max.Select(v=>Convert.ToString(v)));
    }
    public static string? ToString(Array arr)
    {
        throw new NotImplementedException();
    }
}


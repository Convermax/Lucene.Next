using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public sealed class ArrayUtil
{
    private static readonly string PARSING_EXCEPTION_MESSAGE = "Unable to parse";
    /// <summary>
    /// Maximum length for an array (int.MaxValue - RamUsageEstimator.NUM_BYTES_ARRAY_HEADER).
    /// </summary>
    public static readonly int MAX_ARRAY_LENGTH = int.MaxValue - RamUsageEstimator.NUM_BYTES_ARRAY_HEADER;
    // no instance
    private ArrayUtil()
    {
    }

    /*
     Begin Apache Harmony code
     
     Revision taken on Friday, June 12. https://svn.apache.org/repos/asf/harmony/enhanced/classlib/archive/java6/modules/luni/src/main/java/java/lang/Integer.java
     
     */
    /// <summary>
    /// Parses a char array into an int.
    /// </summary>
    /// <param name = "chars">the character array</param>
    /// <param name = "offset">The offset into the array</param>
    /// <param name = "len">The length</param>
    /// <returns>the int</returns>
    /// <exception cref = "NumberFormatException">if it can't parse</exception>
    public static int ParseInt(char[] chars, int offset, int len)
    {
        return ParseInt(chars, offset, len, 10);
    }

    /// <summary>
    /// Parses the string argument as if it was an int value and returns the result. Throws
    /// NumberFormatException if the string does not represent an int quantity. The second argument
    /// specifies the radix to use when parsing the value.
    /// </summary>
    /// <param name = "chars">a string representation of an int quantity.</param>
    /// <param name = "radix">the base to use for conversion.</param>
    /// <returns>int the value represented by the argument</returns>
    /// <exception cref = "NumberFormatException">if the argument could not be parsed as an int quantity.</exception>
    public static int ParseInt(char[] chars, int offset, int len, int radix)
    {
        if (chars == null || radix < Character.MinRadix || radix > Character.MaxRadix)
        {
            throw new NumberFormatException();
        }

        int i = 0;
        if (len == 0)
        {
            throw new NumberFormatException("chars length is 0");
        }

        bool negative = chars[offset + i] == '-';
        if (negative && ++i == len)
        {
            throw new NumberFormatException("can't convert to an int");
        }

        if (negative == true)
        {
            offset++;
            len--;
        }

        return Parse(chars, offset, len, radix, negative);
    }

    private static int Parse(char[] chars, int offset, int len, int radix, bool negative)
    {
        int max = int.MinValue / radix;
        int result = 0;
        for (int i = 0; i < len; i++)
        {
            int digit = Character.Digit(chars[i + offset], radix);
            if (digit == -1)
            {
                throw new NumberFormatException(PARSING_EXCEPTION_MESSAGE);
            }

            if (max > result)
            {
                throw new NumberFormatException(PARSING_EXCEPTION_MESSAGE);
            }

            int next = result * radix - digit;
            if (next > result)
            {
                throw new NumberFormatException(PARSING_EXCEPTION_MESSAGE);
            }

            result = next;
        }

        if (!negative)
        {
            result = -result;
            if (result < 0)
            {
                throw new NumberFormatException(PARSING_EXCEPTION_MESSAGE);
            }
        }

        return result;
    }

    /*
     
     END APACHE HARMONY CODE
     */
    /// <summary>
    /// Returns an array size &gt;= minTargetSize, generally over-allocating exponentially to achieve
    /// amortized linear-time cost as the array grows.
    /// 
    /// <p>NOTE: this was originally borrowed from Python 2.4.2 listobject.c sources (attribution in
    /// LICENSE.txt), but has now been substantially changed based on discussions from java-dev thread
    /// with subject "Dynamic array reallocation algorithms", started on Jan 12 2010.
    /// </summary>
    /// <param name = "minTargetSize">Minimum required value to be returned.</param>
    /// <param name = "bytesPerElement">Bytes used by each element of the array. See constants in {@link
    ///     RamUsageEstimator}.</param>
    /// <remarks>@lucene.internal</remarks>
    public static int Oversize(int minTargetSize, int bytesPerElement)
    {
        if (minTargetSize < 0)
        {
            // catch usage that accidentally overflows int
            throw new ArgumentException("invalid array size " + minTargetSize);
        }

        if (minTargetSize == 0)
        {
            // wait until at least one element is requested
            return 0;
        }

        if (minTargetSize > MAX_ARRAY_LENGTH)
        {
            throw new ArgumentException("requested array size " + minTargetSize + " exceeds maximum array in java (" + MAX_ARRAY_LENGTH + ")");
        }

        // asymptotic exponential growth by 1/8th, favors
        // spending a bit more CPU to not tie up too much wasted
        // RAM:
        int extra = minTargetSize >> 3;
        if (extra < 3)
        {
            // for very small arrays, where constant overhead of
            // realloc is presumably relatively high, we grow
            // faster
            extra = 3;
        }

        int newSize = minTargetSize + extra;
        // add 7 to allow for worst case byte alignment addition below:
        if (newSize + 7 < 0 || newSize + 7 > MAX_ARRAY_LENGTH)
        {
            // int overflowed, or we exceeded the maximum array length
            return MAX_ARRAY_LENGTH;
        }

        if (Constants.JRE_IS_64BIT)
        {
            // round up to 8 byte alignment in 64bit env
            return bytesPerElement switch
            {
                4 => (newSize + 1) & 0x7ffffffe,
                2 => (newSize + 3) & 0x7ffffffc,
                1 => (newSize + 7) & 0x7ffffff8,
                8 => newSize,
                _ => newSize
            };
        }
        else
        {
            // In 32bit jvm, it's still 8-byte aligned,
            // but the array header is 12 bytes, not a multiple of 8.
            // So saving 4,12,20,28... bytes of data is the most cost-effective.
            return bytesPerElement switch
            {
                1 => ((newSize + 3) & 0x7ffffff8) + 4,
                2 => ((newSize + 1) & 0x7ffffffc) + 2,
                4 => (newSize & 0x7ffffffe) + 1,
                8 => newSize,
                _ => newSize
            };
        }
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static T[] GrowExact<T>(T[] array, int newLength)
    {
        if(newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }

        T[] copy = new T[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static T[] Grow<T>(T[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static T[] Grow<T>(T[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            int newLength = Oversize(minSize, RamUsageEstimator.NUM_BYTES_OBJECT_REF);
            return GrowExact(array, newLength);
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static short[] GrowExact(short[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }

        short[] copy = new short[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static short[] Grow(short[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return GrowExact(array, Oversize(minSize, sizeof(short)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static short[] Grow(short[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static float[] GrowExact(float[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        float[] copy = new float[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static float[] Grow(float[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            float[] copy = new float[Oversize(minSize, sizeof(float))];
            Array.Copy(array, 0, copy, 0, array.Length);
            return copy;
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static float[] Grow(float[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static double[] GrowExact(double[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        double[] copy = new double[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static double[] Grow(double[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return GrowExact(array, Oversize(minSize, sizeof(double)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static double[] Grow(double[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static int[] GrowExact(int[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        int[] copy = new int[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minLength}, generally over-allocating
    /// exponentially, but never allocating more than {@code maxLength} elements.
    /// </summary>
    public static int[] GrowInRange(int[] array, int minLength, int maxLength)
    {
        if (Asserts.Enabled && !(minLength >= 0))
            throw new InvalidOperationException("length must be positive (got " + minLength + "): likely integer overflow?");
        if (minLength > maxLength)
        {
            throw new ArgumentException("requested minimum array length " + minLength + " is larger than requested maximum array length " + maxLength);
        }

        if (array.Length >= minLength)
        {
            return array;
        }

        int potentialLength = Oversize(minLength, sizeof(int));
        return GrowExact(array, Math.Min(maxLength, potentialLength));
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minLength} but not over {@code maxLength},
    /// growing exponentially if it needs to grow.
    /// </summary>
    public static float[] GrowInRange(float[] array, int minLength, int maxLength)
    {
        if (Asserts.Enabled && !(minLength >= 0))
            throw new InvalidOperationException("minLength must be positive (got " + minLength + "): likely integer overflow?");
        if (minLength > maxLength)
        {
            throw new ArgumentException("requested minimum array length " + minLength + " is larger than requested maximum array length " + maxLength);
        }

        if (array.Length >= minLength)
        {
            return array;
        }

        int potentialLength = Oversize(minLength, sizeof(float));
        return GrowExact(array, Math.Min(maxLength, potentialLength));
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static int[] Grow(int[] array, int minSize)
    {
        return GrowInRange(array, minSize, int.MaxValue);
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially, and it will not copy the origin data to the new array
    /// </summary>
    public static int[] GrowNoCopy(int[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return new int[Oversize(minSize, sizeof(int))];
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static int[] Grow(int[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static long[] GrowExact(long[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        long[] copy = new long[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static long[] Grow(long[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return GrowExact(array, Oversize(minSize, sizeof(long)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially, and it will not copy the origin data to the new array
    /// </summary>
    public static long[] GrowNoCopy(long[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return new long[Oversize(minSize, sizeof(long))];
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static long[] Grow(long[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static byte[] GrowExact(byte[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        byte[] copy = new byte[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static byte[] Grow(byte[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return GrowExact(array, Oversize(minSize, sizeof(byte)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially, and it will not copy the origin data to the new array
    /// </summary>
    public static byte[] GrowNoCopy(byte[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            // whoever asks for an array without its content cannot rely on zeros either
            return GC.AllocateUninitializedArray<byte>(Oversize(minSize, sizeof(byte)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static byte[] Grow(byte[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns a new array whose size is exact the specified {@code newLength} without over-allocating
    /// </summary>
    public static char[] GrowExact(char[] array, int newLength)
    {
        if (newLength < array.Length)
        {
            throw new IndexOutOfRangeException("Unable to grow array");
        }
        char[] copy = new char[newLength];
        Array.Copy(array, 0, copy, 0, array.Length);
        return copy;
    }

    /// <summary>
    /// Returns an array whose size is at least {@code minSize}, generally over-allocating
    /// exponentially
    /// </summary>
    public static char[] Grow(char[] array, int minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("size must be positive (got " + minSize + "): likely integer overflow?");
        if (array.Length < minSize)
        {
            return GrowExact(array, Oversize(minSize, sizeof(char)));
        }
        else
            return array;
    }

    /// <summary>
    /// Returns a larger array, generally over-allocating exponentially
    /// </summary>
    public static char[] Grow(char[] array)
    {
        return Grow(array, 1 + array.Length);
    }

    /// <summary>
    /// Returns hash of chars in range start (inclusive) to end (inclusive)
    /// </summary>
    public static int GetHashCode(char[] array, int start, int end)
    {
        int code = 0;
        for (int i = end - 1; i >= start; i--)
            code = code * 31 + array[i];
        return code;
    }

    /// <summary>
    /// Swap values stored in slots <code>i</code> and <code>j</code>
    /// </summary>
    public static void Swap<T>(T[] arr, int i, int j)
    {
        T tmp = arr[i];
        arr[i] = arr[j];
        arr[j] = tmp;
    }

    // intro-sorts
    /// <summary>
    /// Sorts the given array slice using the {@link Comparator}. This method uses the intro sort
    /// algorithm, but falls back to insertion sort for small arrays.
    /// </summary>
    /// <param name = "fromIndex">start index (inclusive)</param>
    /// <param name = "toIndex">end index (exclusive)</param>
    /// <remarks>@seeIntroSorter</remarks>
    public static void IntroSort<T>(T[] a, int fromIndex, int toIndex, IComparer<T> comp)
    {
        if (toIndex - fromIndex <= 1)
            return;
        new ArrayIntroSorter<T>(a, comp).Sort(fromIndex, toIndex);
    }

    /// <summary>
    /// Sorts the given array using the {@link Comparator}. This method uses the intro sort algorithm,
    /// but falls back to insertion sort for small arrays.
    /// </summary>
    /// <remarks>@seeIntroSorter</remarks>
    public static void IntroSort<T>(T[] a, IComparer<T> comp)
    {
        IntroSort(a, 0, a.Length, comp);
    }

    /// <summary>
    /// Sorts the given array slice in natural order. This method uses the intro sort algorithm, but
    /// falls back to insertion sort for small arrays.
    /// </summary>
    /// <param name = "fromIndex">start index (inclusive)</param>
    /// <param name = "toIndex">end index (exclusive)</param>
    /// <remarks>@seeIntroSorter</remarks>
    public static void IntroSort<T>(T[] a, int fromIndex, int toIndex)
        where T : IComparable<T>
    {
        if (toIndex - fromIndex <= 1)
            return;
        IntroSort(a, fromIndex, toIndex, Comparator.NaturalOrder<T>());
    }

    /// <summary>
    /// Sorts the given array in natural order. This method uses the intro sort algorithm, but falls
    /// back to insertion sort for small arrays.
    /// </summary>
    /// <remarks>@seeIntroSorter</remarks>
    public static void IntroSort<T>(T[] a)
        where T : IComparable<T>
    {
        IntroSort(a, 0, a.Length);
    }

    // tim sorts:
    /// <summary>
    /// Sorts the given array slice using the {@link Comparator}. This method uses the Tim sort
    /// algorithm, but falls back to binary sort for small arrays.
    /// </summary>
    /// <param name = "fromIndex">start index (inclusive)</param>
    /// <param name = "toIndex">end index (exclusive)</param>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(T[] a, int fromIndex, int toIndex, IComparer<T> comp)
    {
        if (toIndex - fromIndex <= 1)
            return;
        new ArrayTimSorter<T>(a, comp, a.Length / 64).Sort(fromIndex, toIndex);
    }

    /// <summary>
    /// Sorts the given array using the {@link Comparator}. This method uses the Tim sort algorithm,
    /// but falls back to binary sort for small arrays.
    /// </summary>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(T[] a, IComparer<T> comp)
    {
        TimSort(a, 0, a.Length, comp);
    }

    /// <summary>
    /// Sorts the given array slice in natural order. This method uses the Tim sort algorithm, but
    /// falls back to binary sort for small arrays.
    /// </summary>
    /// <param name = "fromIndex">start index (inclusive)</param>
    /// <param name = "toIndex">end index (exclusive)</param>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(T[] a, int fromIndex, int toIndex)
        where T : IComparable<T>
    {
        if (toIndex - fromIndex <= 1)
            return;
        TimSort(a, fromIndex, toIndex, Comparator.NaturalOrder<T>());
    }

    /// <summary>
    /// Sorts the given array in natural order. This method uses the Tim sort algorithm, but falls back
    /// to binary sort for small arrays.
    /// </summary>
    /// <remarks>@seeTimSorter</remarks>
    public static void TimSort<T>(T[] a)
        where T : IComparable<T>
    {
        TimSort(a, 0, a.Length);
    }

    /// <summary>
    /// Reorganize {@code arr[from:to]} so that the element at offset k is at the same position as if
    /// {@code arr[from:to]} was sorted, and all elements on its left are less than or equal to it, and
    /// all elements on its right are greater than or equal to it.
    /// 
    /// <p>This runs in linear time on average and in {@code n log(n)} time in the worst case.
    /// </summary>
    /// <param name = "arr">Array to be re-organized.</param>
    /// <param name = "from">Starting index for re-organization. Elements before this index will be left as is.</param>
    /// <param name = "to">Ending index. Elements after this index will be left as is.</param>
    /// <param name = "k">Index of element to sort from. Value must be less than 'to' and greater than or equal
    ///     to 'from'.</param>
    /// <param name = "comparator">Comparator to use for sorting</param>
    public static void Select<T>(T[] arr, int from, int to, int k, IComparer<T> comparator)
    {
        new AnonymousIntroSelector<T>(arr, comparator).Select(from, to, k);
    }

    private sealed class AnonymousIntroSelector<T> : IntroSelector
    {
        internal T pivot;
        public override void Swap(int i, int j)
        {
            ArrayUtil.Swap(arr, i, j);
        }

        public override void SetPivot(int i)
        {
            pivot = arr[i];
        }

        public override int ComparePivot(int j)
        {
            return comparator.Compare(pivot, arr[j]);
        }

        private readonly T[] arr;
        private readonly IComparer<T> comparator;
        public AnonymousIntroSelector(T[] arr, IComparer<T> comparator)
        {
            this.arr = arr;
            this.comparator = comparator;
        }
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static byte[] CopyArray(byte[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static byte[] CopyOfSubArray(byte[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        byte[] copy = new byte[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static char[] CopyArray(char[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static char[] CopyOfSubArray(char[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        char[] copy = new char[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static short[] CopyArray(short[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static short[] CopyOfSubArray(short[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        short[] copy = new short[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static int[] CopyArray(int[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static int[] CopyOfSubArray(int[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        int[] copy = new int[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static long[] CopyArray(long[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static long[] CopyOfSubArray(long[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        long[] copy = new long[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static float[] CopyArray(float[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static float[] CopyOfSubArray(float[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        float[] copy = new float[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static double[] CopyArray(double[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static double[] CopyOfSubArray(double[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        double[] copy = new double[to - from];
        Array.Copy(array, from, copy, 0, to - from);
        return copy;
    }

    /// <summary>
    /// Copies an array into a new array.
    /// </summary>
    public static T[] CopyArray<T>(T[] array)
    {
        return CopyOfSubArray(array, 0, array.Length);
    }

    /// <summary>
    /// Copies the specified range of the given array into a new sub array.
    /// </summary>
    /// <param name = "array">the input array</param>
    /// <param name = "from">the initial index of range to be copied (inclusive)</param>
    /// <param name = "to">the final index of range to be copied (exclusive)</param>
    public static T[] CopyOfSubArray<T>(T[] array, int from, int to)
    {
        if (to > array.Length)
        {
            throw new IndexOutOfRangeException();
        }
        int subLength = to - from;
        T[] copy = new T[subLength];
        Array.Copy(array, from, copy, 0, subLength);
        return copy;
    }

    /// <summary>
    /// Comparator for a fixed number of bytes.
    /// </summary>
    /// <summary>
    /// Compare bytes starting from the given offsets. The return value has the same contract as
    /// {@link Comparator#compare(Object, Object)}.
    /// </summary>
    public delegate int ByteArrayComparator(byte[] a, int aI, byte[] b, int bI);

    /// <summary>
    /// Return a comparator for exactly the specified number of bytes.
    /// </summary>
    public static Lucene.Util.ArrayUtil.ByteArrayComparator GetUnsignedComparator(int numBytes)
    {
        if (numBytes == sizeof(long))
        {
            // Used by LongPoint, DoublePoint
            return ArrayUtil.CompareUnsigned8;
        }
        else if (numBytes == sizeof(int))
        {
            // Used by IntPoint, FloatPoint, LatLonPoint, LatLonShape
            return ArrayUtil.CompareUnsigned4;
        }
        else
        {
            return ((a, aOffset, b, bOffset) => DummyArrays.CompareUnsigned(a, aOffset, aOffset + numBytes, b, bOffset, bOffset + numBytes));
        }
    }

    /// <summary>
    /// Compare exactly 8 unsigned bytes from the provided arrays.
    /// </summary>
    public static int CompareUnsigned8(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        return LongUtils.CompareUnsigned((long)(BitUtil.VH_BE_LONG.Get(a, aOffset)), (long)(BitUtil.VH_BE_LONG.Get(b, bOffset)));
    }

    /// <summary>
    /// Compare exactly 4 unsigned bytes from the provided arrays.
    /// </summary>
    public static int CompareUnsigned4(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        return Integer.CompareUnsigned((int)(BitUtil.VH_BE_INT.Get(a, aOffset)), (int)(BitUtil.VH_BE_INT.Get(b, bOffset)));
    }
}
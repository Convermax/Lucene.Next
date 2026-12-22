using static Lucene.Util.ArrayUtil;
using Lucene.Tests.Util;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Util;
public class TestArrayUtil : LuceneTestCase
{
    public TestArrayUtil(ITestOutputHelper helper):base (helper)
    {

    }

    // Ensure ArrayUtil.getNextSize gives linear amortized cost of realloc/copy
    public virtual void TestGrowth()
    {
        int currentSize = 0;
        long copyCost = 0;
        // Make sure ArrayUtil hits int.MaxValue, if we insist:
        while (currentSize != ArrayUtil.MAX_ARRAY_LENGTH)
        {
            int nextSize = ArrayUtil.Oversize(1 + currentSize, RamUsageEstimator.NUM_BYTES_OBJECT_REF);
            AssertThat(nextSize, GreaterThan(currentSize));
            if (currentSize > 0)
            {
                copyCost += currentSize;
                double copyCostPerElement = ((double)(copyCost)) / currentSize;
                AssertThat(copyCostPerElement, LessThan(10.0));
            }

            currentSize = nextSize;
        }
    }

    public virtual void TestMaxSize()
    {
        // intentionally pass invalid elemSizes:
        for (int elemSize = 0; elemSize < 10; elemSize++)
        {
            AssertEquals(ArrayUtil.MAX_ARRAY_LENGTH, ArrayUtil.Oversize(ArrayUtil.MAX_ARRAY_LENGTH, elemSize));
            AssertEquals(ArrayUtil.MAX_ARRAY_LENGTH, ArrayUtil.Oversize(ArrayUtil.MAX_ARRAY_LENGTH - 1, elemSize));
        }
    }

    public virtual void TestTooBig()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            ArrayUtil.Oversize(ArrayUtil.MAX_ARRAY_LENGTH + 1, 1);
        }));
    }

    public virtual void TestExactLimit()
    {
        AssertEquals(ArrayUtil.MAX_ARRAY_LENGTH, ArrayUtil.Oversize(ArrayUtil.MAX_ARRAY_LENGTH, 1));
    }

    public virtual void TestInvalidElementSizes()
    {
        Random rnd = Random();
        int num = AtLeast(10000);
        for (int iter = 0; iter < num; iter++)
        {
            int minTargetSize = rnd.NextInt(ArrayUtil.MAX_ARRAY_LENGTH);
            int elemSize = rnd.NextInt(11);
            int v = ArrayUtil.Oversize(minTargetSize, elemSize);
            AssertThat(v, GreaterThanOrEqualTo(minTargetSize));
        }
    }

    private static int ParseInt(string s)
    {
        int start = Random().NextInt(5);
        char[] chars = new char[s.Length + start + Random().NextInt(4)];
        s.GetChars(0, s.Length, chars, start);
        return ArrayUtil.ParseInt(chars, start, s.Length);
    }

    public virtual void TestParseInt()
    {
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), (() =>
        {
            ParseInt("");
        }));
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), (() =>
        {
            ParseInt("foo");
        }));
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), (() =>
        {
            ParseInt(Convert.ToString(long.MaxValue));
        }));
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), (() =>
        {
            ParseInt("0.34");
        }));
        AssertThat(ParseInt("1"), EqualTo(1));
        AssertThat(ParseInt("-10000"), EqualTo(-10000));
        AssertThat(ParseInt("1923"), EqualTo(1923));
        AssertThat(ParseInt("-1"), EqualTo(-1));
        AssertThat(ArrayUtil.ParseInt("foo 1923 bar".ToCharArray(), 4, 4), EqualTo(1923));
    }

    private int[] CreateRandomArray(int maxSize)
    {
        Random rnd = Random();
        int[] a = new int[rnd.NextInt(maxSize) + 1];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = rnd.NextInt(a.Length);
        }

        return a;
    }

    public virtual void TestIntroSort()
    {
        int num = AtLeast(50);
        for (int i = 0; i < num; i++)
        {
            int[] a1 = CreateRandomArray(2000), a2 = (int[])a1.Clone();
            ArrayUtil.IntroSort(a1);
            DummyArrays.Sort(a2);
            AssertArrayEquals(a2, a1);
            a1 = CreateRandomArray(2000);
            a2 = (int[])a1.Clone();
            ArrayUtil.IntroSort(a1, Collections.ReverseOrder<int>());
            DummyArrays.Sort(a2, Collections.ReverseOrder<int>());
            AssertArrayEquals(a2, a1);
            // reverse back, so we can test that completely backwards sorted array (worst case) is
            // working:
            ArrayUtil.IntroSort(a1);
            DummyArrays.Sort(a2);
            AssertArrayEquals(a2, a1);
        }
    }

    private int[] CreateSparseRandomArray(int maxSize)
    {
        Random rnd = Random();
        int[] a = new int[rnd.NextInt(maxSize) + 1];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = rnd.NextInt(2);
        }

        return a;
    }

    // This is a test for LUCENE-3054 (which fails without the merge sort fall back with stack
    // overflow in most cases)
    public virtual void TestQuickToHeapSortFallback()
    {
        int num = AtLeast(10);
        for (int i = 0; i < num; i++)
        {
            int[] a1 = CreateSparseRandomArray(40000), a2 = (int[])a1.Clone();
            ArrayUtil.IntroSort(a1);
            DummyArrays.Sort(a2);
            AssertArrayEquals(a2, a1);
        }
    }

    public virtual void TestTimSort()
    {
        int num = AtLeast(50);
        for (int i = 0; i < num; i++)
        {
            int[] a1 = CreateRandomArray(2000), a2 = (int[])a1.Clone();
            ArrayUtil.TimSort(a1);
            DummyArrays.Sort(a2);
            AssertArrayEquals(a2, a1);
            a1 = CreateRandomArray(2000);
            a2 = (int[])a1.Clone();
            ArrayUtil.TimSort(a1, Collections.ReverseOrder<int>());
            DummyArrays.Sort(a2, Collections.ReverseOrder<int>());
            AssertArrayEquals(a2, a1);
            // reverse back, so we can test that completely backwards sorted array (worst case) is
            // working:
            ArrayUtil.TimSort(a1);
            DummyArrays.Sort(a2);
            AssertArrayEquals(a2, a1);
        }
    }

    record Item(int val, int order) : IComparable<Item>
    {
        public virtual int CompareTo(Item other)
        {
            return this.order - other.order;
        }

        public override string ToString()
        {
            return Convert.ToString(val);
        }
    }

    public virtual void TestMergeSortStability()
    {
        Random rnd = Random();
        Item[] items = new Item[100];
        for (int i = 0; i < items.Length; i++)
        {
            // half of the items have value but same order. The value of this items is sorted,
            // so they should always be in order after sorting.
            // The other half has defined order, but no (-1) value (they should appear after
            // all above, when sorted).
            bool equal = rnd.NextBoolean();
            items[i] = new Item(equal ? (i + 1) : -1, equal ? 0 : (rnd.NextInt(1000) + 1));
        }

        if (VERBOSE)
            DummySystem.@out.Println("Before: " + DummyArrays.ToString(items));
        // if you replace this with ArrayUtil.quickSort(), test should fail:
        ArrayUtil.TimSort(items);
        if (VERBOSE)
            DummySystem.@out.Println("Sorted: " + DummyArrays.ToString(items));
        Item last = items[0];
        for (int i = 1; i < items.Length; i++)
        {
            Item act = items[i];
            if (act.order == 0)
            {
                // order of "equal" items should be not mixed up
                AssertThat(act.val, GreaterThan(last.val));
            }

            AssertThat(act.order, GreaterThanOrEqualTo(last.order));
            last = act;
        }
    }

    public virtual void TestTimSortStability()
    {
        Random rnd = Random();
        Item[] items = new Item[100];
        for (int i = 0; i < items.Length; i++)
        {
            // half of the items have value but same order. The value of this items is sorted,
            // so they should always be in order after sorting.
            // The other half has defined order, but no (-1) value (they should appear after
            // all above, when sorted).
            bool equal = rnd.NextBoolean();
            items[i] = new Item(equal ? (i + 1) : -1, equal ? 0 : (rnd.NextInt(1000) + 1));
        }

        if (VERBOSE)
            DummySystem.@out.Println("Before: " + DummyArrays.ToString(items));
        // if you replace this with ArrayUtil.quickSort(), test should fail:
        ArrayUtil.TimSort(items);
        if (VERBOSE)
            DummySystem.@out.Println("Sorted: " + DummyArrays.ToString(items));
        Item last = items[0];
        for (int i = 1; i < items.Length; i++)
        {
            Item act = items[i];
            if (act.order == 0)
            {
                // order of "equal" items should be not mixed up
                AssertThat(act.val, GreaterThan(last.val));
            }

            AssertThat(act.order, GreaterThanOrEqualTo(last.order));
            last = act;
        }
    }

    // should produce no exceptions
    public virtual void TestEmptyArraySort()
    {
        int[] a = new int[0];
        ArrayUtil.IntroSort(a);
        ArrayUtil.TimSort(a);
        ArrayUtil.IntroSort(a, Collections.ReverseOrder<int>());
        ArrayUtil.TimSort(a, Collections.ReverseOrder<int>());
    }

    public virtual void TestSelect()
    {
        for (int iter = 0; iter < 100; ++iter)
        {
            DoTestSelect();
        }
    }

    private void DoTestSelect()
    {
        int from = Random().NextInt(5);
        int to = from + TestUtil.NextInt(Random(), 1, 10000);
        int max = Random().NextBoolean() ? Random().NextInt(100) : Random().NextInt(100000);
        int[] arr = new int[from + to + Random().NextInt(5)];
        for (int i = 0; i < arr.Length; ++i)
        {
            arr[i] = TestUtil.NextInt(Random(), 0, max);
        }

        int k = TestUtil.NextInt(Random(), from, to - 1);
        int[] expected = (int[])arr.Clone();
        DummyArrays.Sort(expected, from, to);
        int[] actual = (int[])arr.Clone();
        ArrayUtil.Select(actual, from, to, k, Comparator.NaturalOrder<int>());
        AssertEquals(expected[k], actual[k]);
        for (int i = 0; i < actual.Length; ++i)
        {
            if (i < from || i >= to)
            {
                AssertEquals(arr[i], actual[i]);
            }
            else if (i <= k)
            {
                AssertThat(actual[i], LessThanOrEqualTo(actual[k]));
            }
            else
            {
                AssertThat(actual[i], GreaterThanOrEqualTo(actual[k]));
            }
        }
    }

    public virtual void TestGrowExact()
    {
        AssertArrayEquals(new short[] { 1, 2, 3, 0 }, GrowExact(new short[] { 1, 2, 3 }, 4));
        AssertArrayEquals(new short[] { 1, 2, 3, 0, 0 }, GrowExact(new short[] { 1, 2, 3 }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new short[] { 1, 2, 3 }, Random().NextInt(3))));
        AssertArrayEquals(new int[] { 1, 2, 3, 0 }, GrowExact(new int[] { 1, 2, 3 }, 4));
        AssertArrayEquals(new int[] { 1, 2, 3, 0, 0 }, GrowExact(new int[] { 1, 2, 3 }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new int[] { 1, 2, 3 }, Random().NextInt(3))));
        AssertArrayEquals(new long[] { 1, 2, 3, 0 }, GrowExact(new long[] { 1, 2, 3 }, 4));
        AssertArrayEquals(new long[] { 1, 2, 3, 0, 0 }, GrowExact(new long[] { 1, 2, 3 }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new long[] { 1, 2, 3 }, Random().NextInt(3))));
        AssertArrayEquals(new float[] { 0.1F, 0.2F, 0.3F, 0 }, GrowExact(new float[] { 0.1F, 0.2F, 0.3F }, 4), 0.001F);
        AssertArrayEquals(new float[] { 0.1F, 0.2F, 0.3F, 0, 0 }, GrowExact(new float[] { 0.1F, 0.2F, 0.3F }, 5), 0.001F);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new float[] { 1, 2, 3 }, Random().NextInt(3))));
        AssertArrayEquals(new double[] { 0.1, 0.2, 0.3, 0 }, GrowExact(new double[] { 0.1, 0.2, 0.3 }, 4), 0.001);
        AssertArrayEquals(new double[] { 0.1, 0.2, 0.3, 0, 0 }, GrowExact(new double[] { 0.1, 0.2, 0.3 }, 5), 0.001);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new double[] { 0.1, 0.2, 0.3 }, Random().NextInt(3))));
        AssertArrayEquals(new byte[] { 1, 2, 3, 0 }, GrowExact(new byte[] { 1, 2, 3 }, 4));
        AssertArrayEquals(new byte[] { 1, 2, 3, 0, 0 }, GrowExact(new byte[] { 1, 2, 3 }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new byte[] { 1, 2, 3 }, Random().NextInt(3))));
        AssertArrayEquals(new char[] { 'a', 'b', 'c', '\0' }, GrowExact(new char[] { 'a', 'b', 'c' }, 4));
        AssertArrayEquals(new char[] { 'a', 'b', 'c', '\0', '\0' }, GrowExact(new char[] { 'a', 'b', 'c' }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new byte[] { (byte)'a', (byte)'b', (byte)'c' }, Random().NextInt(3))));
        AssertArrayEquals(new string[] { "a1", "b2", "c3", null }, GrowExact(new string[] { "a1", "b2", "c3" }, 4));
        AssertArrayEquals(new string[] { "a1", "b2", "c3", null, null }, GrowExact(new string[] { "a1", "b2", "c3" }, 5));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => GrowExact(new string[] { "a", "b", "c" }, Random().NextInt(3))));
    }

    public virtual void TestGrowInRange()
    {
        int[] array = new int[]
        {
            1,
            2,
            3
        };
        // If minLength is negative, maxLength does not matter
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, 4)));
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, 0)));
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, -1)));
        }

        // If minLength > maxLength, we throw an exception
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => GrowInRange(array, 1, 0)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => GrowInRange(array, 4, 3)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => GrowInRange(array, 5, 4)));
        // If minLength is sufficient, we return the array
        AssertSame(array, GrowInRange(array, 1, 4));
        AssertSame(array, GrowInRange(array, 1, 2));
        AssertSame(array, GrowInRange(array, 1, 1));
        int minLength = 4;
        int maxLength = int.MaxValue;
        // The array grows normally if maxLength permits
        AssertEquals(Oversize(minLength, sizeof(int)), GrowInRange(new int[] { 1, 2, 3 }, minLength, maxLength).Length);
        // The array grows to maxLength if maxLength is limiting
        AssertEquals(minLength, GrowInRange(new int[] { 1, 2, 3 }, minLength, minLength).Length);
    }

    public virtual void TestGrowInRangeFloat()
    {
        float[] array = new float[]
        {
            1F,
            2F,
            3F
        };
        // If minLength is negative, maxLength does not matter
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, 4)));
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, 0)));
            ExpectThrows(typeof(InvalidOperationException), (() => GrowInRange(array, -1, -1)));
        }

        // If minLength > maxLength, we throw an exception
        ExpectThrows(typeof(ArgumentException), (() => GrowInRange(array, 1, 0)));
        ExpectThrows(typeof(ArgumentException), (() => GrowInRange(array, 4, 3)));
        ExpectThrows(typeof(ArgumentException), (() => GrowInRange(array, 5, 4)));
        // If minLength is sufficient, we return the array
        AssertSame(array, GrowInRange(array, 1, 4));
        AssertSame(array, GrowInRange(array, 1, 2));
        AssertSame(array, GrowInRange(array, 1, 1));
        int minLength = 4;
        int maxLength = int.MaxValue;
        // The array grows normally if maxLength permits
        AssertEquals(Oversize(minLength, sizeof(float)), GrowInRange(new float[] { 1F, 2F, 3F }, minLength, maxLength).Length);
        // The array grows to maxLength if maxLength is limiting
        AssertEquals(minLength, GrowInRange(new float[] { 1F, 2F, 3F }, minLength, minLength).Length);
    }

    public virtual void TestCopyOfSubArray()
    {
        short[] shortArray = new short[]
        {
            1,
            2,
            3
        };
        AssertArrayEquals(new short[] { 1 }, CopyOfSubArray(shortArray, 0, 1));
        AssertArrayEquals(new short[] { 1, 2, 3 }, CopyOfSubArray(shortArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(shortArray, 0, 0).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(shortArray, 0, 4 + Random().NextInt(10))));
        int[] intArray = new[]
        {
            1,
            2,
            3
        };
        AssertArrayEquals(new int[] { 1, 2 }, CopyOfSubArray(intArray, 0, 2));
        AssertArrayEquals(new int[] { 1, 2, 3 }, CopyOfSubArray(intArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(intArray, 1, 1).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(intArray, 1, 4 + Random().NextInt(10))));
        long[] longArray = new long []
        {
            1,
            2,
            3
        };
        AssertArrayEquals(new long[] { 2 }, CopyOfSubArray(longArray, 1, 2));
        AssertArrayEquals(new long[] { 1, 2, 3 }, CopyOfSubArray(longArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(longArray, 2, 2).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(longArray, 2, 4 + Random().NextInt(10))));
        float[] floatArray = new[]
        {
            0.1F,
            0.2F,
            0.3F
        };
        AssertArrayEquals(new float[] { 0.2F, 0.3F }, CopyOfSubArray(floatArray, 1, 3), 0.001F);
        AssertArrayEquals(new float[] { 0.1F, 0.2F, 0.3F }, CopyOfSubArray(floatArray, 0, 3), 0.001F);
        AssertEquals(0, CopyOfSubArray(floatArray, 0, 0).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(floatArray, 3, 4 + Random().NextInt(10))));
        double[] doubleArray = new[]
        {
            0.1,
            0.2,
            0.3
        };
        AssertArrayEquals(new double[] { 0.3 }, CopyOfSubArray(doubleArray, 2, 3), 0.001);
        AssertArrayEquals(new double[] { 0.1, 0.2, 0.3 }, CopyOfSubArray(doubleArray, 0, 3), 0.001);
        AssertEquals(0, CopyOfSubArray(doubleArray, 1, 1).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(doubleArray, 0, 4 + Random().NextInt(10))));
        byte[] byteArray = new byte[]
        {
            1,
            2,
            3
        };
        AssertArrayEquals(new byte[] { 1 }, CopyOfSubArray(byteArray, 0, 1));
        AssertArrayEquals(new byte[] { 1, 2, 3 }, CopyOfSubArray(byteArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(byteArray, 1, 1).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(byteArray, 1, 4 + Random().NextInt(10))));
        char[] charArray = new[]
        {
            'a',
            'b',
            'c'
        };
        AssertArrayEquals(new char[] { 'a', 'b' }, CopyOfSubArray(charArray, 0, 2));
        AssertArrayEquals(new char[] { 'a', 'b', 'c' }, CopyOfSubArray(charArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(charArray, 1, 1).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(charArray, 3, 4)));
        string[] objectArray = new[]
        {
            "a1",
            "b2",
            "c3"
        };
        AssertArrayEquals(new string[] { "a1" }, CopyOfSubArray(objectArray, 0, 1));
        AssertArrayEquals(new string[] { "a1", "b2", "c3" }, CopyOfSubArray(objectArray, 0, 3));
        AssertEquals(0, CopyOfSubArray(objectArray, 1, 1).Length);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() => CopyOfSubArray(objectArray, 2, 5)));
    }

    public virtual void TestCompareUnsigned4()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] a = new byte[sizeof(int) + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 3);
        byte[] b = new byte[sizeof(int) + bOffset];
        for (int i = 0; i < sizeof(int); ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
        }

        for (int i = 0; i < sizeof(int); ++i)
        {
            int expected = DummyArrays.CompareUnsigned(a, aOffset, aOffset + sizeof(int), b, bOffset, bOffset + sizeof(int));
            int actual = ArrayUtil.CompareUnsigned4(a, aOffset, b, bOffset);
            AssertEquals(Integer.Signum(expected), Integer.Signum(actual));
            b[bOffset + i] = a[aOffset + i];
        }

        AssertEquals(0, ArrayUtil.CompareUnsigned4(a, aOffset, b, bOffset));
    }

    public virtual void TestCompareUnsigned8()
    {
        int aOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] a = new byte[sizeof(long)  + aOffset];
        int bOffset = TestUtil.NextInt(Random(), 0, 7);
        byte[] b = new byte[sizeof(long)  + bOffset];
        for (int i = 0; i < sizeof(long) ; ++i)
        {
            a[aOffset + i] = (byte)(Random().NextInt(1 << 8));
            do
            {
                b[bOffset + i] = (byte)(Random().NextInt(1 << 8));
            }
            while (b[bOffset + i] == a[aOffset + i]);
        }

        for (int i = 0; i < sizeof(long) ; ++i)
        {
            int expected = DummyArrays.CompareUnsigned(a, aOffset, aOffset + sizeof(long) , b, bOffset, bOffset + sizeof(long) );
            int actual = ArrayUtil.CompareUnsigned8(a, aOffset, b, bOffset);
            AssertEquals(Integer.Signum(expected), Integer.Signum(actual));
            b[bOffset + i] = a[aOffset + i];
        }

        AssertEquals(0, ArrayUtil.CompareUnsigned8(a, aOffset, b, bOffset));
    }
}
using J2N.Numerics;
using Xunit;

namespace System;
public class DummyAssert
{
    public static void AssertEquals<T>(T a, T b)
    {
        Assert.Equal<T>(a, b);
    }


    public static void AssertSame<T>(string message, T a, T b)
        where T: class
    {
        Assert.Same(a, b);
    }
    public static void AssertSame<T>(T a, T b)
    {
        Assert.Same(a, b);
    }

    public static void AssertNotSame<T>(T a, T b)
    {
        Assert.NotSame(a, b);
    }
    public static void AssertNotSame<T>(string message, T a, T b)
    {
        Assert.NotSame(a, b);
    }


    public static void AssertEquals<T>(string message, T a, T b)
    {
        Assert.Equal(a, b);
    }
    public static void AssertEquals<T>(string message, T a, T b, T precision)
    {
        throw new NotImplementedException();
    }
    public static void AssertEquals(float a, float b, float precision)
    {
        Assert.Equal(a, b, precision);
    }
    public static void AssertEquals(float a, float? b, float precision)
    {
        if (b is null)
            Assert.Fail();
        Assert.Equal(a, b.Value, precision);
    }
    public static void AssertEquals(int a, int b, int precision)
    {
        Assert.True(Math.Abs(a - b) <= precision);
    }
    public static void AssertEquals(double a, double b, double precision)
    {
        Assert.Equal(a, b, precision);
    }
    public static void AssertNotEquals<T>(T a, T b)
    {
        Assert.NotEqual(a, b);
    }

    public static void AssertNotEquals<T>(string message, T a, T b)
    {
        Assert.NotEqual(a, b);
    }

    public static void AssertArrayEquals<T>(T[] a, T[] b)
    {
        Assert.Equal(a, b);
    }

    public static void AssertArrayEquals(Array a, Array b)
    {
        throw new NotImplementedException();
    }


    public static void AssertArrayEquals<T>(T[] a, T[] b, T precision)
    {
        throw new NotImplementedException();
    }
    public static void AssertArrayEquals<T>(string message, T[] a, T[] b)
    {
        throw new NotImplementedException();
    }

    public static void AssertArrayEquals<T>(string message, T[] a, T[] b, T precision)
    {
        throw new NotImplementedException();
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

    public static void AssertNull<T>(string message, T a)
    {
        Assert.Null(a);
    }

    public static void AssertNotNull<T>(T a)
    {
        Assert.NotNull(a);
    }

    public static void AssertNotNull<T>(string message, T a)
    {
        Assert.NotNull(a);
    }

    public static void AssertFalse(string message, bool a)
    {
        Assert.False(a);
    }

    public static void AssertTrue(string message, bool a)
    {
        Assert.True(a, message);
    }

    public static void AssertThrows(Type type, Action cb)
    {
        Assert.Throws(type, cb);
    }
    public static void AssertThrows(string description, Type type, Action cb)
    {
        Assert.Throws(type, cb);
    }

    public static void Fail()
    {
        throw new NotImplementedException();
    }
    public static void Fail(string reason)
    {
        throw new NotImplementedException();
    }

    public static bool RandomBoolean()
    {
        throw new NotImplementedException();
    }
    public static System.BitSet RandomSet()
    {
        throw new NotImplementedException();
    }
    public static System.BitSet RandomSet(int numBits, float percentSet)
    {
        throw new NotImplementedException();
    }

    public static bool Frequently()
    {
        throw new NotImplementedException();

    }

    public static void AssertArrayEquals(string descrption, Array fields1, Array fields2)
    {
        throw new NotImplementedException();
    }
}
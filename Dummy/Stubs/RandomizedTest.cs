
using Xunit;

namespace System;
public class RandomizedTest:DummyAssert
{
    public static void AssumeFalse(string msg, bool condition)
    {
        Assert.False(condition, msg);
    }

    public static void AssumeFalse(bool v)
    {
        throw new NotImplementedException();
    }

    public static void AssumeNoException(string msg, Exception e)
    {
        throw new NotImplementedException();
    }

    public static void AssumeTrue(string msg, bool condition)
    {
        Assert.True(condition, msg);
    }

    public static RandomizedContext GetContext()
    {
        throw new NotImplementedException();
    }

    public static Random GetRandom()
    {
        return new Random();
    }

    public static string RandomAsciiLettersOfLength(int v)
    {
        throw new NotImplementedException();
    }

    public static T RandomFrom<T>(T[] value)
    {
        return value[GetRandom().NextInt(0, value.Length)];
    }

    public static int RandomIntBetween(int min, int max)
    {
        return min + GetRandom().NextInt(max + 1 - min);
    }
    public static long RandomLongBetween(long v1, long v2)
    {
        throw new NotImplementedException();
    }
    public static byte[] RandomBytesOfLength(int v)
    {
        throw new NotImplementedException();
    }

    public static int RandomLong()
    {
        throw new NotImplementedException();
    }

    public static float RandomFloat()
    {
        throw new NotImplementedException();
    }

    public static double RandomDouble()
    {
        throw new NotImplementedException();
    }
    public static int RandomInt()
    {
        throw new NotImplementedException();
    }

    public static void Sleep(int v)
    {
        throw new NotImplementedException();
    }

    public static bool IsNightly()
    {
        return false;
    }
    public static int AtMost(int val)
    {
        throw new NotImplementedException();
    }
}
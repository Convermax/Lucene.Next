
using J2N;
using J2N.Text;
using System.Text;
using Xunit;

namespace System;
public class RandomizedTest:DummyAssert
{
    public static void AssumeFalse(string msg, bool condition)
    {
        Assert.SkipWhen(condition, msg);
    }

    public static void AssumeFalse(bool v)
    {
        Assert.SkipWhen(v, "Assumption failed");
    }

    public static void AssumeNoException(string msg, Exception e)
    {
        if (e is not null)
            Assert.Skip(string.IsNullOrEmpty(msg) ? e.Message : $"{msg}: {e.Message}");
    }

    public static void AssumeTrue(string msg, bool condition)
    {
        Assert.SkipUnless(condition, msg);
    }

    public static RandomizedContext GetContext()
    {
        return RandomizedContext.Current();
    }

    public static Random GetRandom()
    {
        return RandomizedContext.Current().GetRandom();
    }
    private static char[] JavaAsciiLetter =
      [.. ("abcdefghijklmnopqrstuvwxyz" +
       "ABCDEFGHIJKLMNOPQRSTUVWXYZ")];
    public static string RandomAsciiLettersOfLength(int v)
    {
        var random = GetRandom();
        var sb = new StringBuilder(v);
        for(var i = 0; i< v; i++)
        {
            sb.Append(JavaAsciiLetter[random.NextInt(0, JavaAsciiLetter.Length)]);
        }
        return sb.ToString();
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
        return RandomNumbers.RandomLongBetween(GetRandom(), v1, v2);
    }
    public static byte[] RandomBytesOfLength(int v)
    {
        var bytes = new byte[v];
        GetRandom().NextBytes(bytes);
        return bytes;
    }

    public static long RandomLong()
    {
        return GetRandom().NextLong();
    }

    public static float RandomFloat()
    {
        return GetRandom().NextFloat(float.MinValue, float.MaxValue);
    }

    public static double RandomDouble()
    {
        return GetRandom().NextDouble();
    }
    public static int RandomInt()
    {
        return RandomIntBetween(int.MinValue, int.MaxValue);
    }

    public static void Sleep(int v)
    {
        Thread.Sleep(v);
    }

    public static bool IsNightly()
    {
        return DummySystem.SystemPropertyAsBoolean("tests.nightly", false);
    }
    public static int AtMost(int val)
    {
        return RandomIntBetween(0, val);
    }
}
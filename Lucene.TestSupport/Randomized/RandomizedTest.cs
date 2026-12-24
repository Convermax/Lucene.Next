using Xunit;

namespace Lucene.Support;

public class RandomizedTest : JUnitAssert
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

    public static T RandomFrom<T>(T[] value)
    {
        return value[GetRandom().NextInt(0, value.Length)];
    }

    public static int RandomIntBetween(int min, int max)
    {
        long range = (long)max - min + 1;
        return unchecked((int)(min + (range <= int.MaxValue ? GetRandom().NextInt((int)range) : GetRandom().NextLong(range))));
    }

    public static long RandomLongBetween(long v1, long v2)
    {
        return RandomNumbers.RandomLongBetween(GetRandom(), v1, v2);
    }

    public static long RandomLong()
    {
        return GetRandom().NextLong();
    }

    public static double RandomDouble()
    {
        return GetRandom().NextDouble();
    }

    public static int RandomInt()
    {
        return RandomIntBetween(int.MinValue, int.MaxValue);
    }

    public static bool IsNightly()
    {
        return JavaSystem.SystemPropertyAsBoolean("tests.nightly", false);
    }

    public static int AtMost(int val)
    {
        return RandomIntBetween(0, val);
    }
}

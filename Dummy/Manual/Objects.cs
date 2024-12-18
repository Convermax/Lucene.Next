namespace System;
public class Objects
{
    public static void CheckFromIndexSize(int v, int len, int length)
    {
        throw new NotImplementedException();
    }

    public static void CheckFromIndexSize(long offset, long length, long v)
    {
        throw new NotImplementedException();
    }

    public static void CheckFromToIndex(int start, int end, object value)
    {
        throw new NotImplementedException();
    }

    public static int CheckIndex(int index, int length)
    {
        if (index < 0) throw new IndexOutOfRangeException();
        if (length < 0) throw new IndexOutOfRangeException();
        if (index >= length) throw new IndexOutOfRangeException();
        return index;
    }

    public static long CheckIndex(long v1, long v2)
    {
        throw new NotImplementedException();
    }

    public static int Hash(params object[] objList)
    {
        throw new NotImplementedException();
    }

    public static Func<object, bool> IsNull()
    {
        throw new NotImplementedException();
    }

    public static bool NonNull<T>(T val)
    {
        throw new NotImplementedException();
    }

    public static T RequireNonNull<T>(T? @in)
        where T: notnull
    {
        if (@in is null)
            throw new NullReferenceException();
        return @in;
    }

    public static T RequireNonNull<T>(T @in, string message)
    {
        if (@in is null)
            throw new NullReferenceException(message);
        return @in;
    }

    public static T RequireNonNullElseGet<T>(T? bulkScorer, Func<T> value)
    {
        throw new NotImplementedException();
    }

    public static string ToString(object input)
    {
        throw new NotImplementedException();
    }
}
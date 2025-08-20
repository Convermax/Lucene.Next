using System.Collections;
using System.Drawing;
using System.Reflection;

namespace J2N;
public class Objects
{
    public static int CheckFromIndexSize(int fromIndex, int size, int length)
    {
        if((length | fromIndex | size) < 0 || size > length - fromIndex)
            throw new IndexOutOfRangeException();
        return fromIndex;
    }

    public static void CheckFromIndexSize(long offset, long length, long v)
    {
        throw new NotImplementedException();
    }

    public static int CheckFromToIndex(int fromIndex, int toIndex, int length)
    {
        if (fromIndex < 0 || fromIndex > toIndex || toIndex > length)
            throw new IndexOutOfRangeException();
        return fromIndex;
    }

    public static int CheckIndex(int index, int length)
    {
        if (index < 0) throw new IndexOutOfRangeException();
        if (length < 0) throw new IndexOutOfRangeException();
        if (index >= length) throw new IndexOutOfRangeException();
        return index;
    }

    public static long CheckIndex(long index, long length)
    {
        if (index < 0 || index >= length)
            throw new IndexOutOfRangeException();
        return index;
    }

    public static int Hash(params object[] objList)
    {
        return objList.Aggregate(0, (total, next) => HashCode.Combine(total, GetBetterHashCode(next)));
    }

    public static bool Equals(object l, object r)
    {
        if (l is null && r is null)
            return true;
        if (l is null || r is null)
            return false;
        return l.Equals(r);
    }
    public static bool Equals<T>(IComparable<T> a,T  b)
        where T: class
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        return a.CompareTo(b) == 0;
    }
    public static bool Equals<T>(IList<T> a, IList<T> b)
        where T : class
    {
        if (a is null && b is null)
            return true;
        if (a is null || b is null)
            return false;
        return Enumerable.SequenceEqual(a, b);
    }
    public static int GetHashCode(object l)
    {
        throw new NotImplementedException();
    }

    private static int GetBetterHashCode(object next)
    {
        if(next is IDictionary dic)
        {
            return Hash(dic.Keys.Cast<object>().Concat(dic.Values.Cast<object>()).ToArray());
        }
        if(next is IReadOnlyCollection<object> coll)
        {
            return Hash(coll.Cast<object>().ToArray());
        }
        if(next is null)
        {
            return 0;
        }
        return next.GetHashCode();
    }

    public static bool IsNull<T>(T val)
    {
        return val is null;
    }

    public static bool NonNull<T>(T val)
    {
        return val is not null;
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

    public static T RequireNonNullElseGet<T>(T? @in, Func<T> value)
    {
        if (@in is null)
            return value();
        return @in;
    }

    public static string ToString(object input)
    {
        return Convert.ToString(input);
    }
}
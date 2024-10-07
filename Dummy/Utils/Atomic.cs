using J2N.Threading.Atomic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class AtomicUtils
{
    public static int Get(this AtomicInt32 aint)
    {
        return aint.Value;
    }
    public static int AccumulateAndGet(this AtomicInt32 aint, int val, Func<int, int, int> fn)
    {
        throw new NotImplementedException();
    }
    public static int Set(this AtomicInt32 aint, int val)
    {
        return aint.Value = val;
    }
    public static long Get(this AtomicInt64 aint)
    {
        return aint.Value;
    }
    public static int GetOpaque(this AtomicInt32 aint)
    {
        throw new NotImplementedException();
    }
    public static long Set(this AtomicInt64 aint, long val)
    {
        return aint.Value = val;
    }
    public static bool Get(this AtomicBoolean abool)
    {
        return abool.Value;
    }
    public static bool UpdateAndGet(this AtomicInt64 abool, Func<long, long> cb)
    {
        throw new NotImplementedException();
    }
    public static bool Set(this AtomicBoolean aint, bool val)
    {
        return aint.Value = val;
    }
    public static T? Get<T>(this AtomicReference<T> aref)
        where T: class
    {
        return aref.Value;
    }
    public static T? Set<T>(this AtomicReference<T> aref,T val)
        where T : class
    {
        return aref.Value = val;
    }
}

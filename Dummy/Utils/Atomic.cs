using J2N.Threading.Atomic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class AtomicUtils
{
    public static int Get(this AtomicInt32 aint)
    {
        return aint.Value;
    }
    public static int AccumulateAndGet(this AtomicInt32 aint, int val, Func<int, int, int> fn)
    {
        var old = aint.Value;
        var newVal = fn(old, val);
        while (!aint.CompareAndSet(old, newVal))
        {
            old = aint.Value;
            newVal = fn(old, val);
        }
        return newVal;
    }
    public static long AccumulateAndGet(this AtomicInt64 aint, long val, Func<long, long, long> fn)
    {
        var old = aint.Value;
        var newVal = fn(old, val);
        while (!aint.CompareAndSet(old, newVal))
        {
            old = aint.Value;
            newVal = fn(old, val);
        }
        return newVal;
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
        return aint.Value;
    }
    public static long Set(this AtomicInt64 aint, long val)
    {
        return aint.Value = val;
    }
    public static bool Get(this AtomicBoolean abool)
    {
        return abool.Value;
    }
    public static long UpdateAndGet(this AtomicInt64 abool, Func<long, long> cb)
    {
        long oldValue;
        long newValue;
        do
        {
            oldValue = abool.Value;
            newValue = cb(oldValue);
        } while (!abool.CompareAndSet(oldValue, newValue));
        return newValue;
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
    public static T? CompareAndExchange<T>(this AtomicReference<T> aref, T? expected, T? newValue)
        where T : class
    {
        lock (aref)
        {
            var prev = aref.Value;
            if (ReferenceEquals(prev, expected))
            {
                aref.Value = newValue;
            }
            return prev;
        }
    }
}

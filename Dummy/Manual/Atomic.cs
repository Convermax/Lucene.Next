namespace J2N.Threading.Atomic;

/// <summary>Java's AtomicInteger: a number that several objects share. For one that a single class keeps, Interlocked on a field does</summary>
public sealed class AtomicInt32(int value = 0)
{
    private int value = value;

    public int Get() => Volatile.Read(ref value);
    public int GetOpaque() => Volatile.Read(ref value);
    public int IntValue() => Get();
    public long LongValue() => Get();
    public void Set(int newValue) => Interlocked.Exchange(ref value, newValue); // a full fence, as Java's volatile write
    public int GetAndSet(int newValue) => Interlocked.Exchange(ref value, newValue);
    public int IncrementAndGet() => Interlocked.Increment(ref value);
    public int DecrementAndGet() => Interlocked.Decrement(ref value);
    public int AddAndGet(int delta) => Interlocked.Add(ref value, delta);
    public int GetAndIncrement() => Interlocked.Increment(ref value) - 1;
    public int GetAndDecrement() => Interlocked.Decrement(ref value) + 1;
    public int GetAndAdd(int delta) => Interlocked.Add(ref value, delta) - delta;
    public bool CompareAndSet(int expected, int newValue) => Interlocked.CompareExchange(ref value, newValue, expected) == expected;

    public int AccumulateAndGet(int x, Func<int, int, int> accumulate)
    {
        while (true)
        {
            int old = Get(), next = accumulate(old, x);
            if (CompareAndSet(old, next))
                return next;
        }
    }

    public override string ToString() => Get().ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Java's AtomicLong</summary>
public sealed class AtomicInt64(long value = 0)
{
    private long value = value;

    public long Get() => Volatile.Read(ref value);
    public int IntValue() => (int)Get();
    public long LongValue() => Get();
    public void Set(long newValue) => Interlocked.Exchange(ref value, newValue);
    public long GetAndSet(long newValue) => Interlocked.Exchange(ref value, newValue);
    public long IncrementAndGet() => Interlocked.Increment(ref value);
    public long DecrementAndGet() => Interlocked.Decrement(ref value);
    public long AddAndGet(long delta) => Interlocked.Add(ref value, delta);
    public long GetAndIncrement() => Interlocked.Increment(ref value) - 1;
    public long GetAndAdd(long delta) => Interlocked.Add(ref value, delta) - delta;
    public bool CompareAndSet(long expected, long newValue) => Interlocked.CompareExchange(ref value, newValue, expected) == expected;

    public long AccumulateAndGet(long x, Func<long, long, long> accumulate)
    {
        while (true)
        {
            long old = Get(), next = accumulate(old, x);
            if (CompareAndSet(old, next))
                return next;
        }
    }

    public long UpdateAndGet(Func<long, long> update)
    {
        while (true)
        {
            long old = Get(), next = update(old);
            if (CompareAndSet(old, next))
                return next;
        }
    }

    public override string ToString() => Get().ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Java's AtomicBoolean</summary>
public sealed class AtomicBoolean(bool value = false)
{
    private bool value = value;

    public bool Get() => Volatile.Read(ref value);
    public void Set(bool newValue) => Interlocked.Exchange(ref value, newValue);
    public bool GetAndSet(bool newValue) => Interlocked.Exchange(ref value, newValue);
    public bool CompareAndSet(bool expected, bool newValue) => Interlocked.CompareExchange(ref value, newValue, expected) == expected;
    public override string ToString() => Get() ? "true" : "false";
}

/// <summary>Java's AtomicReference. Objects are compared by reference</summary>
public sealed class AtomicReference<T>(T? value = null)
    where T : class
{
    private T? value = value;

    public T? Get() => Volatile.Read(ref value);
    public void Set(T? newValue) => Interlocked.Exchange(ref value, newValue);
    public T? GetAndSet(T? newValue) => Interlocked.Exchange(ref value, newValue);
    public T? CompareAndExchange(T? expected, T? newValue) => Interlocked.CompareExchange(ref value, newValue, expected);
    public bool CompareAndSet(T? expected, T? newValue) => ReferenceEquals(CompareAndExchange(expected, newValue), expected);

    public T? GetAndUpdate(Func<T?, T?> update)
    {
        while (true)
        {
            T? old = Get();
            if (CompareAndSet(old, update(old)))
                return old;
        }
    }

    public override string? ToString() => Get()?.ToString();
}

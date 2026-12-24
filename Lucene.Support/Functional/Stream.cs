namespace Lucene.Support;

public class Stream<T> : IDisposable
    where T : notnull
{
    private readonly IEnumerable<T> enumerable;
    private bool consumed;
    private bool closed;

    public Stream(IEnumerable<T> enumerable)
    {
        this.enumerable = enumerable;
    }

    private void Consume()
    {
        if (consumed)
            throw new InvalidOperationException("stream has already been operated upon or closed");
        consumed = true;
    }

    public TOut Collect<TOut>(Collector<TOut, T, TOut> collector)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(collector);
        foreach (var item in enumerable)
        {
            collector.Add(item);
        }
        return collector.Done();
    }

    public Optional<T> FindAny()
    {
        Consume();
        using var en = enumerable.GetEnumerator();
        return en.MoveNext() ? Optional<T>.Of(en.Current) : Optional<T>.Empty();
    }

    public Stream<T> Distinct()
    {
        Consume();
        return new Stream<T>(enumerable.Distinct());
    }

    public Stream<TOut> FlatMap<TOut>(Func<T, Stream<TOut>> map)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(map);
        return new Stream<TOut>(FlatMapSequence(enumerable, map));
    }

    private static IEnumerable<TOut> FlatMapSequence<TOut>(IEnumerable<T> source, Func<T, Stream<TOut>> map)
        where TOut : notnull
    {
        foreach (var v in source)
        {
            using var inner = map(v);
            if (inner is null)
                continue;
            foreach (var item in inner)
                yield return item;
        }
    }

    public void ForEachOrdered(Action<T> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        foreach (var item in enumerable)
        {
            value(item);
        }
    }

    public Stream<TOut> Map<TOut>(Func<T, TOut> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new Stream<TOut>(enumerable.Select(value));
    }

    public Optional<T> Min(IComparer<T> comparer)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(comparer);
        using var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return Optional<T>.Empty();

        var min = en.Current;
        while (en.MoveNext())
        {
            min = comparer.Compare(en.Current, min) < 0 ? en.Current : min;
        }
        return Optional<T>.Of(min);
    }

    public List<T> ToList()
    {
        Consume();
        return enumerable.ToList();
    }

    public bool AnyMatch(Func<T, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return enumerable.Any(value);
    }

    public bool AllMatch(Func<T, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return enumerable.All(value);
    }

    public DoubleStream MapToDouble(Func<T, double> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new DoubleStream(enumerable.Select(value));
    }

    public LongStream MapToLong(Func<T, long> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new LongStream(enumerable.Select(value));
    }

    public IntStream MapToInt(Func<T, int> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new IntStream(enumerable.Select(value));
    }

    public T[] ToArray()
    {
        Consume();
        return enumerable.ToArray();
    }

    public static Stream<T> Concat(params Stream<T>[] streams)
    {
        ArgumentNullException.ThrowIfNull(streams);
        foreach (var s in streams)
        {
            ArgumentNullException.ThrowIfNull(s);
            s.Consume();
        }
        return new Stream<T>(streams.SelectMany(v => v.enumerable));
    }

    public IEnumerator<T> GetEnumerator()
    {
        Consume();
        return enumerable.GetEnumerator();
    }

    public Stream<T> Sorted()
    {
        Consume();
        if (typeof(T) == typeof(string))
            return new Stream<T>((IEnumerable<T>)(object)((IEnumerable<string>)(object)enumerable).Order(StringComparer.Ordinal));
        if (typeof(T) == typeof(double))
            return new Stream<T>((IEnumerable<T>)(object)((IEnumerable<double>)(object)enumerable).Order(Comparer<double>.Create(DoubleUtils.Compare)));
        if (typeof(T) == typeof(float))
            return new Stream<T>((IEnumerable<T>)(object)((IEnumerable<float>)(object)enumerable).Order(Comparer<float>.Create(FloatUtils.Compare)));
        return new Stream<T>(enumerable.Order());
    }

    public IntStream FlatMapToInt(Func<T, IntStream> convert)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(convert);
        return new IntStream(FlatMapToIntSequence(enumerable, convert));
    }

    private static IEnumerable<int> FlatMapToIntSequence(IEnumerable<T> source, Func<T, IntStream> convert)
    {
        foreach (var v in source)
        {
            var inner = convert(v);
            if (inner is null)
                continue;
            foreach (var item in inner)
                yield return item;
        }
    }

    public static Stream<T> OfNullable(T v)
    {
        if (v is null)
            return new Stream<T>([]);
        return new Stream<T>([v]);
    }

    public Optional<T> Max(IComparer<T> comparer)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(comparer);
        using var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return Optional<T>.Empty();

        var max = en.Current;
        while (en.MoveNext())
        {
            max = comparer.Compare(en.Current, max) > 0 ? en.Current : max;
        }
        return Optional<T>.Of(max);
    }

    public static Stream<T> Of(params T[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new Stream<T>(args.AsEnumerable());
    }

    public void ForEach(Action<T> action)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(action);
        foreach (var item in enumerable)
        {
            action(item);
        }
    }

    public Stream<T> Sorted(IComparer<T> comparer)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(comparer);
        return new Stream<T>(enumerable.Order(comparer));
    }

    public Stream<T> Filter(Predicate<T> evenPredicate)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(evenPredicate);
        return new Stream<T>(enumerable.Where(v => evenPredicate(v)));
    }

    public Stream<T> Skip(int num)
    {
        Consume();
        if (num < 0)
            throw new ArgumentException($"num < 0: {num}", nameof(num));
        return new Stream<T>(enumerable.Skip(num));
    }

    public int Count()
    {
        Consume();
        return enumerable.Count();
    }

    public Optional<T> FindFirst()
    {
        Consume();
        using var en = enumerable.GetEnumerator();
        return en.MoveNext() ? Optional<T>.Of(en.Current) : Optional<T>.Empty();
    }

    public RRes Reduce<RRes>(RRes initial, Func<RRes, T, RRes> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return enumerable.Aggregate(initial, value);
    }

    public bool NoneMatch(Func<T, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return !enumerable.Any(value);
    }

    public Stream<T> Limit(int maxSize)
    {
        Consume();
        if (maxSize < 0)
            throw new ArgumentException($"maxSize < 0: {maxSize}", nameof(maxSize));
        return new Stream<T>(enumerable.Take(maxSize));
    }

    public void Dispose()
    {
        if (closed)
            return;
        closed = true;
        consumed = true;
        if (enumerable is IDisposable di)
        {
            di.Dispose();
        }
    }

    public LongStream FlatMapToLong(Func<T, Stream<long>> deleg)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(deleg);
        return new LongStream(FlatMapSequence(enumerable, deleg));
    }

    public DoubleStream FlatMapToDouble(Func<T, Stream<double>> deleg)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(deleg);
        return new DoubleStream(FlatMapSequence(enumerable, deleg));
    }
}

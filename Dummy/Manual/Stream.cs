using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Stream<T>:IDisposable
    where T: notnull
{
    private IEnumerable<T> enumerable;

    public Stream(IEnumerable<T> enumerable)
    {
        this.enumerable = enumerable;
    }

    public TOut Collect<TOut>(Collector<TOut, T, TOut> collector)
    {
        foreach(var item in enumerable)
        {
            collector.Add(item);
        }
        return collector.Done();
    }

    public Optional<T> FindAny()
    {
        return new Optional<T>(enumerable.FirstOrDefault());
    }
    public Stream<T> Distinct()
    {
        return new Stream<T>(enumerable.Distinct());
    }

    public Stream<TOut> FlatMap<TOut>(Func<T, Stream<TOut>> map)
    {
        return new Stream<TOut>(enumerable.SelectMany(v => map(v).enumerable));
    }

    public void ForEachOrdered(Action<T> value)
    {
        foreach (var item in enumerable)
        {
            value(item);
        }
    }

    public Stream<TOut> Map<TOut>(Func<T,TOut> value)
    {
        return new Stream<TOut>(enumerable.Select(value));
    }
    public Optional<T> Min(IComparer<T> comparer)
    {
        var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return Optional<T>.Empty();

        var max = en.Current;
        while (en.MoveNext())
        {
            max = comparer.Compare(en.Current, max) < 0 ? en.Current : max;
        }
        return new Optional<T>(max);
    }

    public List<T> ToList()
    {
        return enumerable.ToList();
    }
    public bool AnyMatch(Func<T, bool> value)
    {
        return enumerable.Any(value);
    }
    public bool AllMatch(Func<T, bool> value)
    {
        return enumerable.All(value);
    }




    public DoubleStream MapToDouble(Func<T, double> value)
    {
        return new DoubleStream(enumerable.Select(value));
    }

    public LongStream MapToLong(Func<T, long> value)
    {
        return new LongStream(enumerable.Select(value));
    }

    public Optional<T> Max()
    {
        throw new NotImplementedException();
    }
    public IntStream MapToInt(Func<T, int> value)
    {
        return new IntStream(enumerable.Select(v => value(v)));
    }

    public T[] ToArray()
    {
        return enumerable.ToArray();
    }

    public static Stream<T> Concat(params Stream<T>[] streams)
    {
        return new Stream<T>(streams.SelectMany(v=>v.enumerable));
    }

    public IEnumerator<T> GetEnumerator()
    {
        return enumerable.GetEnumerator();
    }

    public Stream<T> Sorted()
    {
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
        return DummyArrays.Stream(enumerable.SelectMany(v => convert(v)));
    }

    public static Stream<T> OfNullable(T v)
    {
        if (v is null)
            return new Stream<T>(new T[0]);
        return new Stream<T>(new[] { v });
    }

    public Optional<T> Reduce(Func<T, T, T> sum)
    {
        var result = enumerable.GetEnumerator();
        if (!result.MoveNext())
            return Optional<T>.Empty();
        T res = result.Current;
        while(result.MoveNext())
        {
            res = sum(res, result.Current);
        }
        return new Optional<T>(res);
        
    }

    public Optional<T> Max(IComparer<T> comparer)
    {
        var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return Optional<T>.Empty();

        var max = en.Current;
        while (en.MoveNext())
        {
            max = comparer.Compare(en.Current, max) > 0 ? en.Current : max;
        }
        return new Optional<T>(max);
    }

    public static Stream<T> Of(params T[] args)
    {
        return new Stream<T>(args.AsEnumerable());
    }

    public void ForEach(Action<T> action)
    {
        foreach(var item in enumerable)
        {
            action(item);
        }
    }

    public Stream<T> Sorted(IComparer<T> comparer)
    {
        return new Stream<T>(enumerable.Order(comparer));
    }

    public Stream<T> Filter(Predicate<T> evenPredicate)
    {
        return new Stream<T>(enumerable.Where(v=>evenPredicate(v)));
    }
    public Stream<T> Skip(int num)
    {
        return new Stream<T>(enumerable.Skip(num));
    }
    public int Count()
    {
        return enumerable.Count();
    }

    public Optional<T> FindFirst()
    {
        return new Optional<T>(enumerable.FirstOrDefault());
    }

    public RRes Reduce<RRes>(RRes initial, Func<RRes, T, RRes> value)
    {
        return enumerable.Aggregate(initial, value);
    }

    public bool NoneMatch(Func<T, bool> value)
    {
        return !enumerable.Any(value);
    }

    public Stream<T> Limit(int maxSize)
    {
        if (maxSize < 0)
            throw new ArgumentException($"maxSize < 0: {maxSize}", nameof(maxSize));
        return new Stream<T>(enumerable.Take(maxSize));
    }

    public void Dispose()
    {
        if(enumerable is IDisposable di)
        {
            di.Dispose();
        }
    }

    public LongStream FlatMapToLong(Func<T, Stream<long>> deleg)
    {
        return new LongStream(enumerable.SelectMany(v => deleg(v).enumerable));
    }

    public DoubleStream FlatMapToDouble(Func<T, Stream<double>> deleg)
    {
        return new DoubleStream(enumerable.SelectMany(v => deleg(v).enumerable));
    }
}

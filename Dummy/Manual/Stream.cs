using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Stream<T>
{
    private IEnumerable<T> enumerable;

    public Stream(IEnumerable<T> enumerable)
    {
        this.enumerable = enumerable;
    }

    public TOut Collect<TOut>(Func<T, T, TOut> func)
    {
        throw new NotImplementedException();
    }

    public Optional<T> FindAny()
    {
        throw new NotImplementedException();
    }
    public Stream<T> Distinct()
    {
        throw new NotImplementedException();
    }

    public Stream<TOut> FlatMap<TOut>(Func<T, Stream<TOut>> value)
    {
        throw new NotImplementedException();
    }

    public void ForEachOrdered(Action<T> value)
    {
        throw new NotImplementedException();
    }

    public Stream<TOut> Map<TOut>(Func<T,TOut> value)
    {
        throw new NotImplementedException();
    }

    public List<T> ToList()
    {
        throw new NotImplementedException();
    }
    public bool AnyMatch(Func<T, bool> value)
    {
        throw new NotImplementedException();
    }
    public bool AllMatch(Func<T, bool> value)
    {
        throw new NotImplementedException();
    }




    public DoubleStream MapToDouble(Func<T, double> value)
    {
        throw new NotImplementedException();
    }

    public LongStream MapToLong(Func<T, long> value)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }

    public static Stream<TArg> Concat<TArg>(params Stream<TArg>[] streams)
    {
        throw new NotImplementedException();
    }

    public IEnumerator<T> GetEnumerator()
    {
        throw new NotImplementedException();
    }

    public Stream<T> Sorted()
    {
        throw new NotImplementedException();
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

    public Optional<TRes> Reduce<TRes>(Func<T, TRes, TRes> sum)
    {
        throw new NotImplementedException();
    }

    public Optional<T> Max(IComparer<T> comparer)
    {
        throw new NotImplementedException();
    }

    public static Stream<T> Of(params T[] args)
    {
        return new Stream<T>(args.AsEnumerable());
    }

    public void ForEach(Action<T> action)
    {
        throw new NotImplementedException();
    }

    public Stream<T> Sorted(IComparer<T> comparer)
    {
        throw new NotImplementedException();
    }

    public Stream<T> Filter(Predicate<T> evenPredicate)
    {
        return new Stream<T>(enumerable.Where(v=>evenPredicate(v)));
    }

    public int Count()
    {
        throw new NotImplementedException();
    }

    public Optional<T> FindFirst()
    {
        throw new NotImplementedException();
    }

    public RRes Reduce<RRes>(RRes initial, Func<RRes, T, RRes> value)
    {
        throw new NotImplementedException();
    }
}

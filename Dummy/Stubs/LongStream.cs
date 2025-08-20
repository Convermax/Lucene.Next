

using static System.Runtime.InteropServices.JavaScript.JSType;

namespace J2N;
public class LongStream
{
    private IEnumerable<long> enumerable;

    public LongStream(IEnumerable<long> enumerable)
    {
        this.enumerable = enumerable;
    }

    public static LongStream Concat(params LongStream[] longStream)
    {
        return new LongStream(longStream.SelectMany(v => v.enumerable));
    }

    public static LongStream Of(params long[] longs)
    {
        return new LongStream(longs);
    }

    public Stream<T> MapToObj<T>(Func<long, T> toString)
    {
        return new Stream<T>(enumerable.Select(toString));
    }
    public LongStream Filter(Func<long, bool> value)
    {
        return new LongStream(enumerable.Where(value));
    }
    public long Sum()
    {
        return enumerable.Sum();
    }
    public OptionalLong Min()
    {
        var list = enumerable.ToList();
        return list.Count == 0
            ? new OptionalLong(null)
            : new OptionalLong(list.Min());
    }
    public OptionalLong Max()
    {
        var list = enumerable.ToList();
        return list.Count == 0
            ? new OptionalLong(null)
            : new OptionalLong(list.Max());
    }

    public void ForEach(Action<long> insertWithOverflow)
    {
        foreach (var item in enumerable)
        {
            insertWithOverflow(item);
        }
    }

    public Stream<long> Boxed()
    {
        return new Stream<long>(enumerable);
    }

    public LongStream Sorted()
    {
        return new LongStream(enumerable.Order());
    }
    public OptionalLong Average()
    {
        var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return new OptionalLong(null);
        var seed = en.Current;
        var count = 1;
        while(en.MoveNext())
        {
            seed += en.Current;
            count++;
        }
        return new OptionalLong(seed / count);
    }


    public long[] ToArray()
    {
        return enumerable.ToArray();
    }

    public LongSummaryStatistics SummaryStatistics()
    {
        long min = long.MaxValue, max = long.MinValue, count = 0, sum = 0;
        foreach(long i in enumerable)
        {
            count++;
            max = Math.Max(i, max);
            min = Math.Min(i, min);

            sum += i;
        }

        return new LongSummaryStatistics
        {
            Average = ((double)sum) / count,
            Max = max,
            Min = min,
            Count = count,
            Sum = sum
        };
    }

    public int Count()
    {
        return enumerable.Count();
    }

    public DoubleStream MapToDouble(Func<long, double> value)
    {
        return new DoubleStream(enumerable.Select(value));
    }
}

public class LongSummaryStatistics
{
    public double Average { get; internal set; }
    public long Max { get; internal set; }
    public long Min { get; internal set; }
    public long Count { get; internal set; }
    public long Sum { get; internal set; }
}
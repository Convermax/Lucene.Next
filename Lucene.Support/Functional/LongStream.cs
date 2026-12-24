namespace Lucene.Support;

public class LongStream
{
    private readonly IEnumerable<long> enumerable;
    private bool consumed;

    public LongStream(IEnumerable<long> enumerable)
    {
        this.enumerable = enumerable;
    }

    private void Consume()
    {
        if (consumed)
            throw new InvalidOperationException("stream has already been operated upon or closed");
        consumed = true;
    }

    public static LongStream Concat(params LongStream[] longStream)
    {
        ArgumentNullException.ThrowIfNull(longStream);
        foreach (var s in longStream)
        {
            ArgumentNullException.ThrowIfNull(s);
            s.Consume();
        }
        return new LongStream(longStream.SelectMany(v => v.enumerable));
    }

    public static LongStream Of(params long[] longs)
    {
        ArgumentNullException.ThrowIfNull(longs);
        return new LongStream(longs);
    }

    public Stream<T> MapToObj<T>(Func<long, T> toString)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(toString);
        return new Stream<T>(enumerable.Select(toString));
    }

    public LongStream Filter(Func<long, bool> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
        return new LongStream(enumerable.Where(value));
    }

    public long Sum()
    {
        Consume();
        long sum = 0;
        foreach (long v in enumerable)
        {
            unchecked { sum += v; }
        }
        return sum;
    }

    public OptionalLong Min()
    {
        Consume();
        using var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return OptionalLong.Empty();
        long min = en.Current;
        while (en.MoveNext())
        {
            if (en.Current < min)
                min = en.Current;
        }
        return OptionalLong.Of(min);
    }

    public OptionalLong Max()
    {
        Consume();
        using var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return OptionalLong.Empty();
        long max = en.Current;
        while (en.MoveNext())
        {
            if (en.Current > max)
                max = en.Current;
        }
        return OptionalLong.Of(max);
    }

    public void ForEach(Action<long> insertWithOverflow)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(insertWithOverflow);
        foreach (var item in enumerable)
        {
            insertWithOverflow(item);
        }
    }

    public Stream<long> Boxed()
    {
        Consume();
        return new Stream<long>(enumerable);
    }

    public LongStream Sorted()
    {
        Consume();
        return new LongStream(enumerable.Order());
    }

    public Optional<double> Average()
    {
        Consume();
        using var en = enumerable.GetEnumerator();
        if (!en.MoveNext())
            return Optional<double>.Empty();
        long sum = en.Current;
        long count = 1;
        while (en.MoveNext())
        {
            unchecked { sum += en.Current; }
            count++;
        }
        return Optional<double>.Of((double)sum / count);
    }

    public long[] ToArray()
    {
        Consume();
        return enumerable.ToArray();
    }

    public LongSummaryStatistics SummaryStatistics()
    {
        Consume();
        long min = long.MaxValue, max = long.MinValue, count = 0, sum = 0;
        foreach (long i in enumerable)
        {
            count++;
            max = Math.Max(i, max);
            min = Math.Min(i, min);
            unchecked { sum += i; }
        }

        return new LongSummaryStatistics
        {
            Average = count > 0 ? ((double)sum) / count : 0.0,
            Max = max,
            Min = min,
            Count = count,
            Sum = sum
        };
    }

    public int Count()
    {
        Consume();
        return enumerable.Count();
    }

    public DoubleStream MapToDouble(Func<long, double> value)
    {
        Consume();
        ArgumentNullException.ThrowIfNull(value);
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

    public override string ToString()
    {
        return $"{GetType().Name}{{count={Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}, sum={Sum.ToString(System.Globalization.CultureInfo.InvariantCulture)}, min={Min.ToString(System.Globalization.CultureInfo.InvariantCulture)}, average={Average.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}, max={Max.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}";
    }
}

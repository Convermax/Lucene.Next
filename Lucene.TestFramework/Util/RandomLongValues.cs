namespace Lucene.Tests.Util;

/// <summary>
/// A random distribution of {@code long} values with definite bounds: every value returned by {@link
/// #nextValue()} is within {@link #bounds()}.
///
/// <p>The available {@link Distribution}s are chosen to exercise the different encodings of numeric
/// doc values. {@link #nextBound()} returns {@link Bounds} that are useful for range queries over
/// data from this distribution.
/// </summary>
public sealed class RandomLongValues
{
    /// <summary>
    /// The shapes of data that can be generated.
    /// </summary>
    public enum Distribution
    {
        /// <summary>
        /// Uniform values in a small range around zero.
        /// </summary>
        SmallRange,
        /// <summary>
        /// A single value.
        /// </summary>
        Constant,
        /// <summary>
        /// Between 2 and 200 distinct, widely spaced values.
        /// </summary>
        FewDistinct,
        /// <summary>
        /// Uniform values just above {@link Long#MinValue}.
        /// </summary>
        NearMin,
        /// <summary>
        /// Uniform values just below {@link Long#MaxValue}.
        /// </summary>
        NearMax,
        /// <summary>
        /// Only values at, or very close to, both ends of the {@code long} range.
        /// </summary>
        Extremes,
        /// <summary>
        /// Values of the form {@code base + k * gcd}, with a base that is often near an extreme.
        /// </summary>
        Gcd,
        /// <summary>
        /// Uniform values over the whole {@code long} range.
        /// </summary>
        FullRange,
        /// <summary>
        /// Positive and negative powers of two, and their immediate neighbours.
        /// </summary>
        PowersOfTwo
    }

    /// <summary>
    /// Creates values from a randomly chosen {@link Distribution}.
    /// </summary>
    public static RandomLongValues Random(Random random)
    {
        Distribution[] all = Enum.GetValues<Distribution>();
        return Of(random, all[random.NextInt(all.Length)]);
    }

    /// <summary>
    /// Creates values from the given {@link Distribution}.
    /// </summary>
    public static RandomLongValues Of(Random random, Distribution distribution)
    {
        switch (distribution)
        {
            case Distribution.SmallRange:
                return Uniform(random, -100, 10000);
            case Distribution.Constant:
                {
                    long constant = RandomAnchor(random);
                    return Uniform(random, constant, constant);
                }
            case Distribution.FewDistinct:
                {
                    long[] distinct = new long[TestUtil.NextInt(random, 2, 200)];
                    for (int i = 0; i < distinct.Length; i++)
                    {
                        distinct[i] = random.NextBoolean() ? random.NextLong() : RandomAnchor(random);
                    }

                    return OneOf(random, distinct);
                }
            case Distribution.NearMin:
                {
                    long width = TestUtil.NextLong(random, 0, 1 << random.NextInt(1, 20));
                    return Uniform(random, long.MinValue, long.MinValue + width);
                }
            case Distribution.NearMax:
                {
                    long width = TestUtil.NextLong(random, 0, 1 << random.NextInt(1, 20));
                    return Uniform(random, long.MaxValue - width, long.MaxValue);
                }
            case Distribution.Extremes:
                return OneOf(random, long.MinValue, long.MaxValue, long.MinValue + random.NextInt(1, 3), long.MaxValue - random.NextInt(1, 3));
            case Distribution.Gcd:
                {
                    long gcd = random.NextInt(4) switch
                    {
                        0 => random.NextInt(2, 100),
                        1 => TestUtil.NextLong(random, 2, 1L << 20),
                        2 => TestUtil.NextLong(random, 2, long.MaxValue),
                        _ => 1L << random.NextInt(1, 62)
                    };
                    long @base = RandomAnchor(random);
                    // unsigned arithmetic: MaxValue - base may exceed MaxValue
                    long maxMultiplier = unchecked((long)((ulong)(long.MaxValue - @base) / (ulong)gcd));
                    long multiplierLimit = 1L << random.NextInt(4, 21);
                    long multiplierBound = ((ulong)maxMultiplier).CompareTo((ulong)multiplierLimit) < 0 ? maxMultiplier : multiplierLimit;
                    // multiplierBound * gcd <= MaxValue - base, so neither expression below overflows
                    return new RandomLongValues(random, @base, @base + multiplierBound * gcd, () => @base + TestUtil.NextLong(random, 0, multiplierBound) * gcd);
                }
            case Distribution.FullRange:
                return Uniform(random, long.MinValue, long.MaxValue);
            case Distribution.PowersOfTwo:
                {
                    long[] pool = new long[63 * 5 * 2];
                    int n = 0;
                    for (int power = 0; power < 63; power++)
                    {
                        for (int offset = -2; offset <= 2; offset++)
                        {
                            long value = (1L << power) + offset;
                            pool[n++] = value;
                            pool[n++] = -value;
                        }
                    }

                    return OneOf(random, pool);
                }
            default:
                throw new ArgumentException("Unknown distribution: " + distribution.Name());
        }
    }

    /// <summary>
    /// An inclusive range of {@code long} values.
    /// </summary>
    public sealed record Bounds
    {
        public long min { get; init; }
        public long max { get; init; }

        public Bounds(long min, long max)
        {
            if (min > max)
            {
                throw new ArgumentException("min " + min + " is greater than max " + max);
            }

            this.min = min;
            this.max = max;
        }

        public long Min() => min;
        public long Max() => max;

        public bool Contains(long value)
        {
            return min <= value && value <= max;
        }

        public bool Contains(Bounds other)
        {
            return min <= other.min && other.max <= max;
        }

        public bool Overlaps(Bounds other)
        {
            return min <= other.max && other.min <= max;
        }
    }

    private readonly Random random;
    private readonly Bounds bounds;
    private readonly Func<long> sampler;

    private RandomLongValues(Random random, long min, long max, Func<long> sampler)
    {
        this.random = random;
        this.bounds = new Bounds(min, max);
        this.sampler = sampler;
    }

    private static RandomLongValues Uniform(Random random, long min, long max)
    {
        return new RandomLongValues(random, min, max, () => TestUtil.NextLong(random, min, max));
    }

    private static RandomLongValues OneOf(Random random, params long[] candidates)
    {
        long min = long.MaxValue;
        long max = long.MinValue;
        foreach (long candidate in candidates)
        {
            min = Math.Min(min, candidate);
            max = Math.Max(max, candidate);
        }

        return new RandomLongValues(random, min, max, () => candidates[random.NextInt(candidates.Length)]);
    }

    private static long RandomAnchor(Random random)
    {
        return random.NextInt(6) switch
        {
            0 => long.MinValue,
            1 => long.MinValue + random.NextInt(1000),
            2 => 0,
            3 => TestUtil.NextLong(random, -100, 100),
            4 => long.MaxValue - random.NextInt(1000),
            _ => random.NextLong()
        };
    }

    /// <summary>
    /// The range that every value returned by {@link #nextValue()} is within.
    /// </summary>
    public Bounds GetBounds()
    {
        return bounds;
    }

    /// <summary>
    /// Returns a random value from this distribution.
    /// </summary>
    public long NextValue()
    {
        return sampler();
    }

    /// <summary>
    /// Returns bounds that are useful for a range query over this distribution. They may contain, be
    /// contained by, overlap, or be adjacent to or far from {@link #bounds()}.
    /// </summary>
    public Bounds NextBound()
    {
        switch (random.NextInt(6))
        {
            case 0:
                return NextContainingBound();
            case 1:
                return NextContainedBound();
            case 2:
            case 3:
                return NextOverlappingBound();
            case 4:
                return NextDisjointBound();
            default:
                {
                    long a = random.NextLong();
                    long b = random.NextLong();
                    return new Bounds(Math.Min(a, b), Math.Max(a, b));
                }
        }
    }

    /// <summary>
    /// Returns bounds that contain all of {@link #bounds()}, and may be equal to it.
    /// </summary>
    public Bounds NextContainingBound()
    {
        return new Bounds(NextAtOrBelow(bounds.Min()), NextAtOrAbove(bounds.Max()));
    }

    /// <summary>
    /// Returns bounds that are within {@link #bounds()}, and may be equal to it.
    /// </summary>
    public Bounds NextContainedBound()
    {
        long a = NextPointWithin();
        long b = NextPointWithin();
        return new Bounds(Math.Min(a, b), Math.Max(a, b));
    }

    /// <summary>
    /// Returns bounds that share at least one value with {@link #bounds()}.
    /// </summary>
    public Bounds NextOverlappingBound()
    {
        long shared = NextPointWithin();
        return new Bounds(NextAtOrBelow(shared), NextAtOrAbove(shared));
    }

    /// <summary>
    /// Returns bounds that share no value with {@link #bounds()}, if there is room for them.
    /// </summary>
    private Bounds NextDisjointBound()
    {
        bool roomBelow = bounds.Min() != long.MinValue;
        bool roomAbove = bounds.Max() != long.MaxValue;
        if (roomBelow && (roomAbove == false || random.NextBoolean()))
        {
            long upper = bounds.Min() - 1;
            return new Bounds(NextAtOrBelow(upper), upper);
        }

        if (roomAbove)
        {
            long lower = bounds.Max() + 1;
            return new Bounds(lower, NextAtOrAbove(lower));
        }

        return NextOverlappingBound();
    }

    private long NextPointWithin()
    {
        return random.NextInt(5) switch
        {
            0 => bounds.Min(),
            1 => bounds.Max(),
            2 or 3 => NextValue(),
            _ => TestUtil.NextLong(random, bounds.Min(), bounds.Max())
        };
    }

    private long NextAtOrBelow(long value)
    {
        return random.NextInt(4) switch
        {
            0 => value,
            1 => value == long.MinValue ? value : value - 1,
            2 => long.MinValue,
            _ => TestUtil.NextLong(random, long.MinValue, value)
        };
    }

    private long NextAtOrAbove(long value)
    {
        return random.NextInt(4) switch
        {
            0 => value,
            1 => value == long.MaxValue ? value : value + 1,
            2 => long.MaxValue,
            _ => TestUtil.NextLong(random, value, long.MaxValue)
        };
    }
}

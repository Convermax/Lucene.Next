using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Documents;

/// <summary>
/// Set of longs, optimized for docvalues usage
/// </summary>
internal sealed class DocValuesLongHashSet : IAccountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(DocValuesLongHashSet));
    private static readonly long MISSING = long.MinValue;
    internal readonly long[] table;
    internal readonly int mask;
    internal readonly bool hasMissingValue;
    internal readonly int size;
    /// <summary>
    /// minimum value in the set, or long.MaxValue for an empty set
    /// </summary>
    internal readonly long minValue;
    /// <summary>
    /// maximum value in the set, or long.MinValue for an empty set
    /// </summary>
    internal readonly long maxValue;
    /// <summary>
    /// Construct a set. Values must be in sorted order.
    /// </summary>
    internal DocValuesLongHashSet(long[] values)
    {
        int tableSize = checked((int)(values.Length * 3L / 2));
        // make it a power of 2
        tableSize = 1 << PackedInts.BitsRequired(tableSize);
        if (Asserts.Enabled && !(tableSize >= values.Length * 3L / 2))
            throw new InvalidOperationException("tableSize>=values.length*3L/2");
        table = new long[tableSize];
        Arrays.Fill(table, MISSING);
        mask = tableSize - 1;
        bool hasMissingValue = false;
        int size = 0;
        // for assert
        long previousValue = long.MinValue;
        foreach (long value in values)
        {
            if (value == MISSING)
            {
                size += hasMissingValue ? 0 : 1;
                hasMissingValue = true;
            }
            else if (Add(value))
            {
                ++size;
            }

            if (Asserts.Enabled && !(value >= previousValue))
                throw new InvalidOperationException("values must be provided in sorted order");
            previousValue = value;
        }

        this.hasMissingValue = hasMissingValue;
        this.size = size;
        this.minValue = values.Length == 0 ? long.MaxValue : values[0];
        this.maxValue = values.Length == 0 ? long.MinValue : values[values.Length - 1];
    }

    private bool Add(long l)
    {
        if (Asserts.Enabled && !(l != MISSING))
            throw new InvalidOperationException("l!=MISSING");
        int slot = l.GetHashCode() & mask;
        for (int i = slot; ; i = (i + 1) & mask)
        {
            if (table[i] == MISSING)
            {
                table[i] = l;
                return true;
            }
            else if (table[i] == l)
            {
                // already added
                return false;
            }
        }
    }

    /// <summary>
    /// <para>
    /// check for membership in the set.
    /// </para>
    /// <para>
    /// You should use <c>MinValue</c> and <c>MaxValue</c> to guide/terminate iteration before
    /// calling this.
    /// </para>
    /// </summary>
    internal bool Contains(long l)
    {
        if (l == MISSING)
        {
            return hasMissingValue;
        }

        int slot = l.GetHashCode() & mask;
        for (int i = slot; ; i = (i + 1) & mask)
        {
            if (table[i] == MISSING)
            {
                return false;
            }
            else if (table[i] == l)
            {
                return true;
            }
        }
    }

    /// <summary>
    /// returns a stream of all values contained in this set
    /// </summary>
    internal LongStream Stream()
    {
        LongStream stream = Arrays.Stream(table).Filter((v) => v != MISSING);
        if (hasMissingValue)
        {
            stream = LongStream.Concat(LongStream.Of(MISSING), stream);
        }

        return stream;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(size, minValue.GetHashCode(), maxValue.GetHashCode(), mask, hasMissingValue.GetHashCode(), Arrays.GetHashCode(table));
    }

    public override bool Equals(object obj)
    {
        if (obj is DocValuesLongHashSet that)
        {
            return size == that.size && minValue == that.minValue && maxValue == that.maxValue && mask == that.mask && hasMissingValue == that.hasMissingValue && Arrays.Equals(table, that.table);
        }

        return false;
    }

    public override string ToString()
    {
        return Stream().MapToObj(Convert.ToString).Collect(Collectors.Joining(", ", "[", "]"));
    }

    /// <summary>
    /// number of elements in the set
    /// </summary>
    internal int Size()
    {
        return size;
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(table);
    }
}

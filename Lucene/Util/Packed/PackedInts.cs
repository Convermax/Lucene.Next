using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// Simplistic compression for array of unsigned long values. Each value is <c>&gt;= 0</c> and <c>&lt;=</c> a specified maximum value. The values are stored as packed ints, with each value consuming a
/// fixed number of bits.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PackedInts
{
    /// <summary>
    /// At most 700% memory overhead, always select a direct implementation.
    /// </summary>
    public static readonly float Fastest = 7F;
    /// <summary>
    /// At most 50% memory overhead, always select a reasonably fast implementation.
    /// </summary>
    public static readonly float Fast = 0.5F;
    /// <summary>
    /// At most 25% memory overhead.
    /// </summary>
    public static readonly float Default = 0.25F;
    /// <summary>
    /// No memory overhead at all, but the returned implementation may be slow.
    /// </summary>
    public static readonly float Compact = 0F;
    // 1K
    /// <summary>
    /// Default amount of memory to use for bulk operations.
    /// </summary>
    public static readonly int DefaultBufferSize = 1024;
    public static readonly string CodecName = "PackedInts";
    public static readonly int VersionMonotonicWithoutZigzag = 2;
    public static readonly int VersionStart = VersionMonotonicWithoutZigzag;
    public static readonly int VersionCurrent = VersionMonotonicWithoutZigzag;
    /// <summary>
    /// Check the validity of a version number.
    /// </summary>
    public static void CheckVersion(int version)
    {
        if (version < VersionStart)
        {
            throw new ArgumentException("Version is too old, should be at least " + VersionStart + " (got " + version + ")");
        }
        else if (version > VersionCurrent)
        {
            throw new ArgumentException("Version is too new, should be at most " + VersionCurrent + " (got " + version + ")");
        }
    }

    /// <summary>
    /// A format to write packed ints.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public enum Format
    {
        /// <summary>
        /// Compact format, all bits are written contiguously.
        /// </summary>
        Packed = 0,
        /// <summary>
        /// A format that may insert padding bits to improve encoding and decoding speed. Since this
        /// format doesn't support all possible bits per value, you should never use it directly, but
        /// rather use <see cref="PackedInts.FastestFormatAndBits(int, int, float)"/> to find the format that
        /// best suits your needs.
        /// </summary>
        /// <remarks>Deprecated: Use <see cref="Packed"/> instead.</remarks>
        PackedSingleBlock = 1
    }

    /// <summary>
    /// Simple class that holds a format and a number of bits per value.
    /// </summary>
    public record FormatAndBits(Format Format, int BitsPerValue)
    {
    }

    /// <summary>
    /// <para>
    /// Try to find the <see cref="Format"/> and number of bits per value that would restore from disk the
    /// fastest reader whose overhead is less than <c>acceptableOverheadRatio</c>.
    /// </para>
    /// <para>
    /// The <c>acceptableOverheadRatio</c> parameter makes sense for random-access <see cref="TextReader"/>s. In case you only plan to perform sequential access on this stream later on, you
    /// should probably use <see cref="PackedInts.Compact"/>.
    /// </para>
    /// <para>
    /// If you don't know how many values you are going to write, use <c>valueCount = -1</c>.
    /// </para>
    /// </summary>
    public static FormatAndBits FastestFormatAndBits(int valueCount, int bitsPerValue, float acceptableOverheadRatio)
    {
        if (valueCount == -1)
        {
            valueCount = int.MaxValue;
        }

        acceptableOverheadRatio = Math.Max(Compact, acceptableOverheadRatio);
        acceptableOverheadRatio = Math.Min(Fastest, acceptableOverheadRatio);
        // in bits
        float acceptableOverheadPerValue = acceptableOverheadRatio * bitsPerValue;
        int maxBitsPerValue = bitsPerValue + (int)acceptableOverheadPerValue;
        int actualBitsPerValue = -1;
        // rounded number of bits per value are usually the fastest
        if (bitsPerValue <= 8 && maxBitsPerValue >= 8)
        {
            actualBitsPerValue = 8;
        }
        else if (bitsPerValue <= 16 && maxBitsPerValue >= 16)
        {
            actualBitsPerValue = 16;
        }
        else if (bitsPerValue <= 32 && maxBitsPerValue >= 32)
        {
            actualBitsPerValue = 32;
        }
        else if (bitsPerValue <= 64 && maxBitsPerValue >= 64)
        {
            actualBitsPerValue = 64;
        }
        else
        {
            actualBitsPerValue = bitsPerValue;
        }

        return new FormatAndBits(Format.Packed, actualBitsPerValue);
    }

    /// <summary>
    /// A decoder for packed integers.
    /// </summary>
    public interface IDecoder
    {
        /// <summary>
        /// The minimum number of long blocks to encode in a single iteration, when using long encoding.
        /// </summary>
        int LongBlockCount { get; }
        /// <summary>
        /// The number of values that can be stored in <c>LongBlockCount</c> long blocks.
        /// </summary>
        int LongValueCount { get; }
        /// <summary>
        /// The minimum number of byte blocks to encode in a single iteration, when using byte encoding.
        /// </summary>
        int ByteBlockCount { get; }
        /// <summary>
        /// The number of values that can be stored in <c>ByteBlockCount</c> byte blocks.
        /// </summary>
        int ByteValueCount { get; }
        /// <summary>
        /// Read <c>iterations * blockCount()</c> blocks from <c>blocks</c>, decode them and
        /// write <c>iterations * valueCount()</c> values into <c>values</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start reading blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start writing values</param>
        /// <param name="iterations">controls how much data to decode</param>
        void Decode(long[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations);
        /// <summary>
        /// Read <c>8 * iterations * blockCount()</c> blocks from <c>blocks</c>, decode them
        /// and write <c>iterations * valueCount()</c> values into <c>values</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start reading blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start writing values</param>
        /// <param name="iterations">controls how much data to decode</param>
        void Decode(byte[] blocks, int blocksOffset, long[] values, int valuesOffset, int iterations);
        /// <summary>
        /// Read <c>iterations * blockCount()</c> blocks from <c>blocks</c>, decode them and
        /// write <c>iterations * valueCount()</c> values into <c>values</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start reading blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start writing values</param>
        /// <param name="iterations">controls how much data to decode</param>
        void Decode(long[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations);
        /// <summary>
        /// Read <c>8 * iterations * blockCount()</c> blocks from <c>blocks</c>, decode them
        /// and write <c>iterations * valueCount()</c> values into <c>values</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start reading blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start writing values</param>
        /// <param name="iterations">controls how much data to decode</param>
        void Decode(byte[] blocks, int blocksOffset, int[] values, int valuesOffset, int iterations);
    }

    /// <summary>
    /// An encoder for packed integers.
    /// </summary>
    public interface IEncoder
    {
        /// <summary>
        /// The minimum number of long blocks to encode in a single iteration, when using long encoding.
        /// </summary>
        int LongBlockCount { get; }
        /// <summary>
        /// The number of values that can be stored in <c>LongBlockCount</c> long blocks.
        /// </summary>
        int LongValueCount { get; }
        /// <summary>
        /// The minimum number of byte blocks to encode in a single iteration, when using byte encoding.
        /// </summary>
        int ByteBlockCount { get; }
        /// <summary>
        /// The number of values that can be stored in <c>ByteBlockCount</c> byte blocks.
        /// </summary>
        int ByteValueCount { get; }
        /// <summary>
        /// Read <c>iterations * valueCount()</c> values from <c>values</c>, encode them and
        /// write <c>iterations * blockCount()</c> blocks into <c>blocks</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start writing blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start reading values</param>
        /// <param name="iterations">controls how much data to encode</param>
        void Encode(long[] values, int valuesOffset, long[] blocks, int blocksOffset, int iterations);
        /// <summary>
        /// Read <c>iterations * valueCount()</c> values from <c>values</c>, encode them and
        /// write <c>8 * iterations * blockCount()</c> blocks into <c>blocks</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start writing blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start reading values</param>
        /// <param name="iterations">controls how much data to encode</param>
        void Encode(long[] values, int valuesOffset, byte[] blocks, int blocksOffset, int iterations);
        /// <summary>
        /// Read <c>iterations * valueCount()</c> values from <c>values</c>, encode them and
        /// write <c>iterations * blockCount()</c> blocks into <c>blocks</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start writing blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start reading values</param>
        /// <param name="iterations">controls how much data to encode</param>
        void Encode(int[] values, int valuesOffset, long[] blocks, int blocksOffset, int iterations);
        /// <summary>
        /// Read <c>iterations * valueCount()</c> values from <c>values</c>, encode them and
        /// write <c>8 * iterations * blockCount()</c> blocks into <c>blocks</c>.
        /// </summary>
        /// <param name="blocks">the long blocks that hold packed integer values</param>
        /// <param name="blocksOffset">the offset where to start writing blocks</param>
        /// <param name="values">the values buffer</param>
        /// <param name="valuesOffset">the offset where to start reading values</param>
        /// <param name="iterations">controls how much data to encode</param>
        void Encode(int[] values, int valuesOffset, byte[] blocks, int blocksOffset, int iterations);
    }

    /// <summary>
    /// A read-only random access array of positive integers.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract class Reader : IAccountable
    {
        /// <summary>
        /// Get the long at the given index. Behavior is undefined for out-of-range indices.
        /// </summary>
        public abstract long Get(int index);
        /// <summary>
        /// Bulk get: read at least one and at most <c>len</c> longs starting from <c>index</c> into <c>arr[off:off+len]</c> and return the actual number of values that have
        /// been read.
        /// </summary>
        public virtual int Get(int index, long[] arr, int off, int len)
        {
            if (Asserts.Enabled && !(len > 0))
                throw new InvalidOperationException("len must be > 0 (got " + len + ")");
            if (Asserts.Enabled && !(index >= 0 && index < Count))
                throw new InvalidOperationException("index>=0&&index<Size()");
            if (Asserts.Enabled && !(off + len <= arr.Length))
                throw new InvalidOperationException("off+len<=arr.length");
            int gets = Math.Min(Count - index, len);
            for (int i = index, o = off, end = index + gets; i < end; ++i, ++o)
            {
                arr[o] = Get(i);
            }

            return gets;
        }

        /// <summary>
        /// </summary>
        /// <returns>the number of values.</returns>
        public abstract int Count { get; }
        public abstract long RamBytesUsed { get; }
        public long this[int index]
        {
            get
            {
                return Get(index);
            }
        }
    }

    /// <summary>
    /// Run-once iterator interface, to decode previously saved PackedInts.
    /// </summary>
    public interface IReaderIterator
    {
        /// <summary>
        /// Returns next value
        /// </summary>
        long Next();
        /// <summary>
        /// Returns at least 1 and at most <c>count</c> next values, the returned ref MUST NOT be
        /// modified
        /// </summary>
        LongsRef Next(int count);
        /// <summary>
        /// Returns number of bits per value
        /// </summary>
        int BitsPerValue { get; }
        /// <summary>
        /// Returns number of values
        /// </summary>
        int Count { get; }
        /// <summary>
        /// Returns the current position
        /// </summary>
        int Ord { get; }
    }

    internal abstract class ReaderIteratorImpl : IReaderIterator
    {
        protected readonly DataInput @in;
        protected readonly int bitsPerValue;
        protected readonly int valueCount;
        protected ReaderIteratorImpl(int valueCount, int bitsPerValue, DataInput @in)
        {
            this.@in = @in;
            this.bitsPerValue = bitsPerValue;
            this.valueCount = valueCount;
        }

        public virtual long Next()
        {
            LongsRef nextValues = Next(1);
            if (Asserts.Enabled && !(nextValues.Length > 0))
                throw new InvalidOperationException("nextValues.length>0");
            long result = nextValues.Longs[nextValues.Offset];
            ++nextValues.Offset;
            --nextValues.Length;
            return result;
        }

        public virtual int BitsPerValue => bitsPerValue;

        public virtual int Count => valueCount;

        public abstract LongsRef Next(int count);
        public abstract int Ord { get; }
    }

    /// <summary>
    /// A packed integer array that can be modified.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract class Mutable : Reader
    {
        /// <returns>the number of bits used to store any given value. Note: This does not imply that
        ///     memory usage is <c>bitsPerValue * #values</c> as implementations are free to use
        ///     non-space-optimal packing of bits.</returns>
        public abstract int BitsPerValue { get; }
        /// <summary>
        /// Set the value at the given index in the array.
        /// </summary>
        /// <param name="index">where the value should be positioned.</param>
        /// <param name="value">a value conforming to the constraints set by the array.</param>
        public abstract void Set(int index, long value);
        /// <summary>
        /// Bulk set: set at least one and at most <c>len</c> longs starting at <c>off</c> in
        /// <c>arr</c> into this mutable, starting at <c>index</c>. Returns the actual number
        /// of values that have been set.
        /// </summary>
        public virtual int Set(int index, long[] arr, int off, int len)
        {
            if (Asserts.Enabled && !(len > 0))
                throw new InvalidOperationException("len must be > 0 (got " + len + ")");
            if (Asserts.Enabled && !(index >= 0 && index < Count))
                throw new InvalidOperationException("index>=0&&index<Size()");
            len = Math.Min(len, Count - index);
            if (Asserts.Enabled && !(off + len <= arr.Length))
                throw new InvalidOperationException("off+len<=arr.length");
            for (int i = index, o = off, end = index + len; i < end; ++i, ++o)
            {
                Set(i, arr[o]);
            }

            return len;
        }

        /// <summary>
        /// Fill the mutable from <c>fromIndex</c> (inclusive) to <c>toIndex</c> (exclusive)
        /// with <c>val</c>.
        /// </summary>
        public virtual void Fill(int fromIndex, int toIndex, long val)
        {
            if (Asserts.Enabled && !(val <= GetMaxValue(BitsPerValue)))
                throw new InvalidOperationException("val<=MaxValue(GetBitsPerValue())");
            if (Asserts.Enabled && !(fromIndex <= toIndex))
                throw new InvalidOperationException("fromIndex<=toIndex");
            for (int i = fromIndex; i < toIndex; ++i)
            {
                Set(i, val);
            }
        }

        /// <summary>
        /// Sets all values to 0.
        /// </summary>
        public virtual void Clear()
        {
            Fill(0, Count, 0);
        }

        public new long this[int index]
        {
            get { return Get(index); }
            set { Set(index, value); }
        }
    }

    /// <summary>
    /// A simple base for Readers that keeps track of valueCount and bitsPerValue.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal abstract class ReaderImpl : Reader
    {
        protected readonly int valueCount;
        protected ReaderImpl(int valueCount)
        {
            this.valueCount = valueCount;
        }

        public override abstract long Get(int index);
        public override int Count => valueCount;
    }

    internal abstract class MutableImpl : PackedInts.Mutable
    {
        protected readonly int valueCount;
        protected readonly int bitsPerValue;
        protected MutableImpl(int valueCount, int bitsPerValue)
        {
            this.valueCount = valueCount;
            if (Asserts.Enabled && !(bitsPerValue > 0 && bitsPerValue <= 64))
                throw new InvalidOperationException("bitsPerValue=" + bitsPerValue);
            this.bitsPerValue = bitsPerValue;
        }

        public override int BitsPerValue => bitsPerValue;

        public override int Count => valueCount;

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(valueCount=" + valueCount + ",bitsPerValue=" + bitsPerValue + ")";
        }
    }

    /// <summary>
    /// A <see cref="TextReader"/> which has all its values equal to 0 (bitsPerValue = 0).
    /// </summary>
    public sealed class NullReader : Reader
    {
        private static readonly NullReader DefaultPackedLongValuesPageSize = new NullReader(PackedLongValues.DefaultPageSize);
        private readonly int valueCount;
        public static NullReader ForCount(int valueCount)
        {
            if (valueCount == PackedLongValues.DefaultPageSize)
            {
                return DefaultPackedLongValuesPageSize;
            }

            return new NullReader(valueCount);
        }

        /// <summary>
        /// Sole constructor.
        /// </summary>
        private NullReader(int valueCount)
        {
            this.valueCount = valueCount;
        }

        public override long Get(int index)
        {
            return 0;
        }

        public override int Get(int index, long[] arr, int off, int len)
        {
            if (Asserts.Enabled && !(len > 0))
                throw new InvalidOperationException("len must be > 0 (got " + len + ")");
            if (Asserts.Enabled && !(index >= 0 && index < valueCount))
                throw new InvalidOperationException("index>=0&&index<valueCount");
            len = Math.Min(len, valueCount - index);
            Arrays.Fill(arr, off, off + len, 0);
            return len;
        }

        public override int Count => valueCount;

        public override long RamBytesUsed => valueCount == PackedLongValues.DefaultPageSize ? 0 : RamUsageEstimator.AlignObjectSize(RamUsageEstimator.NumBytesObjectHeader + sizeof(int));
    }

    /// <summary>
    /// A write-once Writer.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract class Writer
    {
        protected readonly DataOutput @out;
        protected readonly int valueCount;
        internal readonly int bitsPerValue;
        protected Writer(DataOutput @out, int valueCount, int bitsPerValue)
        {
            if (Asserts.Enabled && !(bitsPerValue <= 64))
                throw new InvalidOperationException("bitsPerValue<=64");
            if (Asserts.Enabled && !(valueCount >= 0 || valueCount == -1))
                throw new InvalidOperationException("valueCount>=0||valueCount==-1");
            this.@out = @out;
            this.valueCount = valueCount;
            this.bitsPerValue = bitsPerValue;
        }

        /// <summary>
        /// The format used to serialize values.
        /// </summary>
        protected internal abstract PackedInts.Format Format { get; }
        /// <summary>
        /// Add a value to the stream.
        /// </summary>
        public abstract void Add(long v);
        /// <summary>
        /// The number of bits per value.
        /// </summary>
        public int BitsPerValue()
        {
            return bitsPerValue;
        }

        /// <summary>
        /// Perform end-of-stream operations.
        /// </summary>
        public abstract void Finish();
        /// <summary>
        /// Returns the current ord in the stream (number of values that have been written so far minus
        /// one).
        /// </summary>
        public abstract int Ord { get; }
    }

    /// <summary>
    /// Get a <see cref="IDecoder"/>.
    /// </summary>
    /// <param name="format">the format used to store packed ints</param>
    /// <param name="version">the compatibility version</param>
    /// <param name="bitsPerValue">the number of bits per value</param>
    /// <returns>a decoder</returns>
    public static IDecoder GetDecoder(Format format, int version, int bitsPerValue)
    {
        CheckVersion(version);
        return BulkOperation.Of(format, bitsPerValue);
    }

    /// <summary>
    /// Get an <see cref="IEncoder"/>.
    /// </summary>
    /// <param name="format">the format used to store packed ints</param>
    /// <param name="version">the compatibility version</param>
    /// <param name="bitsPerValue">the number of bits per value</param>
    /// <returns>an encoder</returns>
    public static IEncoder GetEncoder(Format format, int version, int bitsPerValue)
    {
        CheckVersion(version);
        return BulkOperation.Of(format, bitsPerValue);
    }

    /// <summary>
    /// Expert: Restore a <see cref="IReaderIterator"/> from a stream without reading metadata at the
    /// beginning of the stream. This method is useful to restore data from streams which have been
    /// created using <see cref="PackedInts.GetWriterNoHeader(DataOutput, Format, int, int, int)"/>.
    /// </summary>
    /// <param name="in">the stream to read data from, positioned at the beginning of the packed values</param>
    /// <param name="format">the format used to serialize</param>
    /// <param name="version">the version used to serialize the data</param>
    /// <param name="valueCount">how many values the stream holds</param>
    /// <param name="bitsPerValue">the number of bits per value</param>
    /// <param name="mem">how much memory the iterator is allowed to use to read-ahead (likely to speed up
    ///     iteration)</param>
    /// <returns>a ReaderIterator</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="PackedInts.GetWriterNoHeader(DataOutput, Format, int, int, int)"/>
    public static IReaderIterator GetReaderIteratorNoHeader(DataInput @in, Format format, int version, int valueCount, int bitsPerValue, int mem)
    {
        CheckVersion(version);
        return new PackedReaderIterator(format, version, valueCount, bitsPerValue, @in, mem);
    }

    /// <summary>
    /// <para>
    /// Create a packed integer array with the given amount of values initialized to 0. the valueCount
    /// and the bitsPerValue cannot be changed after creation. All Mutables known by this factory are
    /// kept fully in RAM.
    /// </para>
    /// <para>
    /// Positive values of <c>acceptableOverheadRatio</c> will trade space for speed by
    /// selecting a faster but potentially less memory-efficient implementation. An <c>acceptableOverheadRatio</c> of <see cref="PackedInts.Compact"/> will make sure that the most
    /// memory-efficient implementation is selected whereas <see cref="PackedInts.Fastest"/> will make sure
    /// that the fastest implementation is selected.
    /// </para>
    /// </summary>
    /// <param name="valueCount">the number of elements</param>
    /// <param name="bitsPerValue">the number of bits available for any given value</param>
    /// <param name="acceptableOverheadRatio">an acceptable overhead ratio per value</param>
    /// <returns>a mutable packed integer array</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static PackedInts.Mutable GetMutable(int valueCount, int bitsPerValue, float acceptableOverheadRatio)
    {
        FormatAndBits formatAndBits = FastestFormatAndBits(valueCount, bitsPerValue, acceptableOverheadRatio);
        return GetMutable(valueCount, formatAndBits.BitsPerValue, formatAndBits.Format);
    }

    /// <summary>
    /// Same as <see cref="GetMutable(int, int, float)"/> with a pre-computed number of bits per value and
    /// format.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static PackedInts.Mutable GetMutable(int valueCount, int bitsPerValue, PackedInts.Format format)
    {
        if (Asserts.Enabled && !(valueCount >= 0))
            throw new InvalidOperationException("valueCount>=0");
        switch (format)
        {
            case PackedInts.Format.PackedSingleBlock:
                return Packed64SingleBlock.Create(valueCount, bitsPerValue);
            case PackedInts.Format.Packed:
                return new Packed64(valueCount, bitsPerValue);
            default:
                throw new InvalidOperationException();
        }
    }

    /// <summary>
    /// <para>
    /// Expert: Create a packed integer array writer for the given output, format, value count, and
    /// number of bits per value.
    /// </para>
    /// <para>
    /// The resulting stream will be long-aligned. This means that depending on the format which is
    /// used, up to 63 bits will be wasted. An easy way to make sure that no space is lost is to always
    /// use a <c>valueCount</c> that is a multiple of 64.
    /// </para>
    /// <para>
    /// This method does not write any metadata to the stream, meaning that it is your
    /// responsibility to store it somewhere else in order to be able to recover data from the stream
    /// later on:
    /// </para>
    /// <list type="bullet">
    /// <item><description><c>format</c> (using <c>Format.Id</c>),</description></item>
    /// <item><description><c>valueCount</c>,</description></item>
    /// <item><description><c>bitsPerValue</c>,</description></item>
    /// <item><description><see cref="VersionCurrent"/>.</description></item>
    /// </list>
    /// <para>
    /// It is possible to start writing values without knowing how many of them you are actually
    /// going to write. To do this, just pass <c>-1</c> as <c>valueCount</c>. On the other
    /// hand, for any positive value of <c>valueCount</c>, the returned writer will make sure
    /// that you don't write more values than expected and pad the end of stream with zeros in case you
    /// have written less than <c>valueCount</c> when calling <c>TextWriter.Finish()</c>.
    /// </para>
    /// <para>
    /// The <c>mem</c> parameter lets you control how much memory can be used to buffer
    /// changes in memory before flushing to disk. High values of <c>mem</c> are likely to
    /// improve throughput. On the other hand, if speed is not that important to you, a value of <c>0</c> will use as little memory as possible and should already offer reasonable throughput.
    /// </para>
    /// </summary>
    /// <param name="out">the data output</param>
    /// <param name="format">the format to use to serialize the values</param>
    /// <param name="valueCount">the number of values</param>
    /// <param name="bitsPerValue">the number of bits per value</param>
    /// <param name="mem">how much memory (in bytes) can be used to speed up serialization</param>
    /// <returns>a Writer</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="PackedInts.GetReaderIteratorNoHeader(DataInput, Format, int, int, int, int)"/>
    public static Writer GetWriterNoHeader(DataOutput @out, Format format, int valueCount, int bitsPerValue, int mem)
    {
        return new PackedWriter(format, @out, valueCount, bitsPerValue, mem);
    }

    /// <summary>
    /// Returns how many bits are required to hold values up to and including maxValue NOTE: This
    /// method returns at least 1.
    /// </summary>
    /// <param name="maxValue">the maximum value that should be representable.</param>
    /// <returns>the amount of bits needed to represent values from 0 to maxValue.</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static int BitsRequired(long maxValue)
    {
        if (maxValue < 0)
        {
            throw new ArgumentException("maxValue must be non-negative (got: " + maxValue + ")");
        }

        return UnsignedBitsRequired(maxValue);
    }

    /// <summary>
    /// Returns how many bits are required to store <c>bits</c>, interpreted as an unsigned
    /// value. NOTE: This method returns at least 1.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static int UnsignedBitsRequired(long bits)
    {
        return Math.Max(1, 64 - LongUtils.NumberOfLeadingZeros(bits));
    }

    /// <summary>
    /// Returns how many bits are required to hold values up to and including maxValue NOTE: This
    /// method returns at least 1.
    /// </summary>
    /// <param name="maxValue">the maximum int value that should be representable.</param>
    /// <returns>the amount of bits needed to represent values from 0 to maxValue.</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static int BitsRequired(int maxValue)
    {
        if (maxValue < 0)
        {
            throw new ArgumentException("maxValue must be non-negative (got: " + maxValue + ")");
        }

        return UnsignedBitsRequired(maxValue);
    }

    /// <summary>
    /// Returns how many bits are required to store <c>bits</c>, interpreted as an unsigned
    /// value. NOTE: This method returns at least 1.
    /// </summary>
    /// <param name="bits">the int value to be stored, interpreted as unsigned.</param>
    /// <returns>the amount of bits needed to represent the unsigned value.</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static int UnsignedBitsRequired(int bits)
    {
        return Math.Max(1, 32 - Integer.NumberOfLeadingZeros(bits));
    }

    /// <summary>
    /// Calculates the maximum unsigned long that can be expressed with the given number of bits.
    /// </summary>
    /// <param name="bitsPerValue">the number of bits available for any given value.</param>
    /// <returns>the maximum value for the given bits.</returns>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static long GetMaxValue(int bitsPerValue)
    {
        return bitsPerValue == 64 ? long.MaxValue : ~(~0L << bitsPerValue);
    }

    /// <summary>
    /// Copy <c>src[srcPos:srcPos+len]</c> into <c>dest[destPos:destPos+len]</c> using at
    /// most <c>mem</c> bytes.
    /// </summary>
    public static void Copy(PackedInts.Reader src, int srcPos, PackedInts.Mutable dest, int destPos, int len, int mem)
    {
        if (Asserts.Enabled && !(srcPos + len <= src.Count))
            throw new InvalidOperationException("srcPos+len<=src.Count");
        if (Asserts.Enabled && !(destPos + len <= dest.Count))
            throw new InvalidOperationException("destPos+len<=dest.Count");
        int capacity = mem >>> 3;
        if (capacity == 0)
        {
            for (int i = 0; i < len; ++i)
            {
                dest[destPos++] = src[srcPos++];
            }
        }
        else if (len > 0)
        {
            // use bulk operations
            long[] buf = new long[Math.Min(capacity, len)];
            Copy(src, srcPos, dest, destPos, len, buf);
        }
    }

    /// <summary>
    /// Same as <see cref="Copy(PackedInts.Reader, int, PackedInts.Mutable, int, int, int)"/> but using a pre-allocated buffer.
    /// </summary>
    internal static void Copy(PackedInts.Reader src, int srcPos, PackedInts.Mutable dest, int destPos, int len, long[] buf)
    {
        if (Asserts.Enabled && !(buf.Length > 0))
            throw new InvalidOperationException("buf.length>0");
        int remaining = 0;
        while (len > 0)
        {
            int read = src.Get(srcPos, buf, remaining, Math.Min(len, buf.Length - remaining));
            if (Asserts.Enabled && !(read > 0))
                throw new InvalidOperationException("read>0");
            srcPos += read;
            len -= read;
            remaining += read;
            int written = dest.Set(destPos, buf, 0, remaining);
            if (Asserts.Enabled && !(written > 0))
                throw new InvalidOperationException("written>0");
            destPos += written;
            if (written < remaining)
            {
                Array.Copy(buf, written, buf, 0, remaining - written);
            }

            remaining -= written;
        }

        while (remaining > 0)
        {
            int written = dest.Set(destPos, buf, 0, remaining);
            destPos += written;
            remaining -= written;
            Array.Copy(buf, written, buf, 0, remaining);
        }
    }

    /// <summary>
    /// Check that the block size is a power of 2, in the right bounds, and return its log in base 2.
    /// </summary>
    internal static int CheckBlockSize(int blockSize, int minBlockSize, int maxBlockSize)
    {
        if (blockSize < minBlockSize || blockSize > maxBlockSize)
        {
            throw new ArgumentException("blockSize must be >= " + minBlockSize + " and <= " + maxBlockSize + ", got " + blockSize);
        }

        if ((blockSize & (blockSize - 1)) != 0)
        {
            throw new ArgumentException("blockSize must be a power of two, got " + blockSize);
        }

        return Integer.NumberOfTrailingZeros(blockSize);
    }

    /// <summary>
    /// Return the number of blocks required to store <c>size</c> values on <c>blockSize</c>.
    /// </summary>
    internal static int NumBlocks(long size, int blockSize)
    {
        int numBlocks = (int)(size / blockSize) + (size % blockSize == 0 ? 0 : 1);
        if ((long)numBlocks * blockSize < size)
        {
            throw new ArgumentException("size is too large for this block size");
        }

        return numBlocks;
    }
}

public static class PackedIntsFormatExtensions
{
    public static PackedInts.Format ById(int id)
    {
        foreach (PackedInts.Format format in Enum.GetValues<PackedInts.Format>())
        {
            if ((int)format == id)
            {
                return format;
            }
        }
        throw new ArgumentException("Unknown format id: " + id);
    }

    extension(PackedInts.Format id)
    {
        public int Id => (int)id;
    }

    /// <summary>
    /// Computes how many byte blocks are needed to store <c>values</c> values of size <c>bitsPerValue</c>.
    /// </summary>
    public static long GetByteCount(this PackedInts.Format format, int packedIntsVersion, int valueCount, int bitsPerValue)
    {
        switch (format)
        {
            case PackedInts.Format.Packed:
                return (long)Math.Ceiling((double)valueCount * bitsPerValue / 8);
        }
        if (Asserts.Enabled && !(bitsPerValue >= 0 && bitsPerValue <= 64))
            throw new InvalidOperationException("" + bitsPerValue);
        // assume long-aligned
        return 8L * format.GetLongCount(packedIntsVersion, valueCount, bitsPerValue);
    }

    /// <summary>
    /// Computes how many long blocks are needed to store <c>values</c> values of size <c>bitsPerValue</c>.
    /// </summary>
    public static int GetLongCount(this PackedInts.Format format, int packedIntsVersion, int valueCount, int bitsPerValue)
    {
        switch (format)
        {
            case PackedInts.Format.PackedSingleBlock:
                {
                    int valuesPerBlock = 64 / bitsPerValue;
                    return (int)Math.Ceiling((double)valueCount / valuesPerBlock);
                }
        }
        if (Asserts.Enabled && !(bitsPerValue >= 0 && bitsPerValue <= 64))
            throw new InvalidOperationException("" + bitsPerValue);
        long byteCount = GetByteCount(format, packedIntsVersion, valueCount, bitsPerValue);
        if (Asserts.Enabled && !(byteCount < 8L * int.MaxValue))
            throw new InvalidOperationException("byteCount<8L*int.MaxValue");
        return (int)((byteCount + 7) >>> 3);
    }

    /// <summary>
    /// Tests whether the provided number of bits per value is supported by the format.
    /// </summary>
    public static bool IsSupported(this PackedInts.Format format, int bitsPerValue)
    {
        switch (format)
        {
            case PackedInts.Format.PackedSingleBlock:
                return Packed64SingleBlock.IsSupported(bitsPerValue);
        }
        return bitsPerValue >= 1 && bitsPerValue <= 64;
    }

    /// <summary>
    /// Returns the overhead per value, in bits.
    /// </summary>
    public static float GetOverheadPerValue(this PackedInts.Format format, int bitsPerValue)
    {
        switch (format)
        {
            case PackedInts.Format.PackedSingleBlock:
                if (Asserts.Enabled && !IsSupported(format, bitsPerValue))
                    throw new InvalidOperationException("isSupported(bitsPerValue)");
                int valuesPerBlock = 64 / bitsPerValue;
                int overhead = 64 % bitsPerValue;
                return (float)overhead / valuesPerBlock;
        }
        if (Asserts.Enabled && !IsSupported(format, bitsPerValue))
            throw new InvalidOperationException("isSupported(bitsPerValue)");
        return 0f;
    }

    /// <summary>
    /// Returns the overhead ratio (<c>overhead per value / bits per value</c>).
    /// </summary>
    public static float GetOverheadRatio(this PackedInts.Format format, int bitsPerValue)
    {
        if (Asserts.Enabled && !IsSupported(format, bitsPerValue))
            throw new InvalidOperationException("isSupported(bitsPerValue)");
        return GetOverheadPerValue(format, bitsPerValue) / bitsPerValue;
    }
}

using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lucene.Support;

public class ByteBuffer : IDisposable
{
    private static ArrayPool<byte> pool = ArrayPool<byte>.Create();
    private bool pooled;
    private ByteOrder order = ByteOrder.BigEndian;
    protected int limit = 0;
    protected int position = 0;
    public readonly byte[] Array;
    public readonly int ArrayOffset;
    public readonly int Capacity;
    public readonly bool IsReadOnly;
    static ByteBuffer()
    {
        if (!BitConverter.IsLittleEndian)
            throw new NotImplementedException("We make big assumption here that all platforms we host code a little endian for performance reason");
    }

    public ByteBuffer(byte[] bytes, int length, bool pooled) : this(bytes, 0, length)
    {
        this.pooled = pooled;
    }

    public ByteBuffer(byte[] bytes, int bytesOffset, int bytesLimit, bool isReadOnly = false)
    {
        // Read and Write below look at the limit only, so it must not lie outside the array
        if ((uint)bytesOffset > (uint)bytes.Length || (uint)bytesLimit > (uint)(bytes.Length - bytesOffset))
            throw new ArgumentOutOfRangeException(nameof(bytesLimit));

        IsReadOnly = isReadOnly;
        HasArray = !isReadOnly;
        Array = bytes;
        ArrayOffset = bytesOffset;
        Capacity = bytesLimit;
        limit = bytesLimit;
    }

    private ReadOnlySpan<byte> Rest => new(Array, ArrayOffset + position, Remaining);

    public override bool Equals(object? obj)
    {
        return obj is ByteBuffer other && Rest.SequenceEqual(other.Rest);
    }

    public override int GetHashCode()
    {
        int h = 1;
        int p = position;
        for (int i = limit - 1; i >= p; i--)
            h = unchecked(31 * h + (sbyte)Array[ArrayOffset + i]);
        return h;
    }

    public override string ToString() => $"{GetType().FullName}[pos={position} lim={limit} cap={Capacity}]";

    public int Remaining
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return limit - position; }
    }

    public bool HasRemaining
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return position < limit; }
    }

    public int Limit
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return limit; }
        set
        {
            if ((uint)value > (uint)Capacity)
                throw new ArgumentException();

            limit = value;
            if (position > value)
            {
                position = value;
            }
        }
    }

    public ByteOrder Order
    {
        get { return order; }
        set { order = value; }
    }

    public int Position
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return position; }
        set
        {
            if ((uint)value > (uint)limit)
                throw new ArgumentException();

            position = value;
        }
    }

    public readonly bool HasArray;

    public static ByteBuffer Allocate(int byteSize)
    {
        if (byteSize < 0)
            throw new ArgumentException("capacity < 0: " + byteSize);
        return new ByteBuffer(pool.Rent(byteSize), byteSize, true);
    }

    public static ByteBuffer Wrap(byte[] bytes)
    {
        return new ByteBuffer(bytes, bytes.Length, false);
    }

    public static ByteBuffer Wrap(byte[] array, int startIndex, int length)
    {
        ArgumentNullException.ThrowIfNull(array);
        if (startIndex < 0 || length < 0 || startIndex > array.Length - length)
            throw new IndexOutOfRangeException();
        return new ByteBuffer(array, 0, array.Length)
        {
            limit = startIndex + length,
            position = startIndex
        };
    }

    private ref byte At(int index) => ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(Array), ArrayOffset + index);

    // One check for each value. A span would check twice more, which is a fifth of the time of reading doc values
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private T ReadAbsolute<T>(int index) where T : unmanaged
    {
        if ((ulong)(uint)index + (uint)Unsafe.SizeOf<T>() > (ulong)(uint)limit)
            ThrowIndexOutOfRange();
        return Unsafe.ReadUnaligned<T>(ref At(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private T ReadRelative<T>() where T : unmanaged
    {
        int index = position;
        if (index > limit - Unsafe.SizeOf<T>())
            ThrowUnderflow();
        position = index + Unsafe.SizeOf<T>();
        return Unsafe.ReadUnaligned<T>(ref At(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteAbsolute<T>(int index, T value) where T : unmanaged
    {
        if (IsReadOnly)
            ThrowReadOnly();
        if ((ulong)(uint)index + (uint)Unsafe.SizeOf<T>() > (ulong)(uint)limit)
            ThrowIndexOutOfRange();
        Unsafe.WriteUnaligned(ref At(index), value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteRelative<T>(T value) where T : unmanaged
    {
        if (IsReadOnly)
            ThrowReadOnly();
        int index = position;
        if (index > limit - Unsafe.SizeOf<T>())
            ThrowOverflow();
        Unsafe.WriteUnaligned(ref At(index), value);
        position = index + Unsafe.SizeOf<T>();
    }

    [DoesNotReturn]
    private static void ThrowUnderflow() => throw new BufferUnderflowException();

    [DoesNotReturn]
    private static void ThrowOverflow() => throw new BufferOverflowException();

    [DoesNotReturn]
    private static void ThrowIndexOutOfRange() => throw new IndexOutOfRangeException();

    [DoesNotReturn]
    private static void ThrowArgumentOutOfRange() => throw new ArgumentOutOfRangeException("index");

    [DoesNotReturn]
    private static void ThrowReadOnly() => throw new NotSupportedException();

    private short Ordered(short value) => order == ByteOrder.LittleEndian ? value : BinaryPrimitives.ReverseEndianness(value);
    private int Ordered(int value) => order == ByteOrder.LittleEndian ? value : BinaryPrimitives.ReverseEndianness(value);
    private long Ordered(long value) => order == ByteOrder.LittleEndian ? value : BinaryPrimitives.ReverseEndianness(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Get()
    {
        int index = position;
        if (index >= limit)
            ThrowUnderflow();
        position = index + 1;
        return At(index);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Get(int index)
    {
        if ((uint)index >= (uint)limit)
            ThrowArgumentOutOfRange();
        return At(index);
    }

    public void Get(byte[] destination)
    {
        Get(destination, 0, destination.Length);
    }

    public void Get(byte[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (offset < 0 || length < 0 || offset > destination.Length - length)
            throw new IndexOutOfRangeException();
        if (length > Remaining)
            throw new BufferUnderflowException();

        System.Array.Copy(Array, ArrayOffset + position, destination, offset, length);
        position += length;
    }

    public void Get(int excindex, byte[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (excindex < 0 || length < 0 || excindex > limit - length || offset < 0 || offset > destination.Length - length)
            throw new IndexOutOfRangeException();

        System.Array.Copy(Array, ArrayOffset + excindex, destination, offset, length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetInt()
    {
        return Ordered(ReadRelative<int>());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetInt(int index)
    {
        return Ordered(ReadAbsolute<int>(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short GetShort()
    {
        return Ordered(ReadRelative<short>());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short GetShort(int index)
    {
        return Ordered(ReadAbsolute<short>(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetLong()
    {
        return Ordered(ReadRelative<long>());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetLong(int index)
    {
        return Ordered(ReadAbsolute<long>(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float GetFloat(int index)
    {
        return BitConverter.Int32BitsToSingle(GetInt(index));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected int GetAndAssertIndex(int current, int size)
    {
        int newPosition = current + size;
        if (newPosition < 0)
            throw new ArgumentOutOfRangeException(nameof(Position));
        if (newPosition > limit)
            throw new BufferUnderflowException();

        return newPosition;
    }

    public ByteBuffer Duplicate()
    {
        return new ByteBuffer(Array, ArrayOffset, Capacity, IsReadOnly)
        {
            limit = limit,
            position = position
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ByteBuffer PutFloat(float value)
    {
        return PutInt(BitConverter.SingleToInt32Bits(value));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutFloat(int index, float value)
    {
        WriteAbsolute(index, Ordered(BitConverter.SingleToInt32Bits(value)));
    }

    public void Put(ByteBuffer block)
    {
        if (IsReadOnly)
            throw new NotSupportedException();
        ArgumentNullException.ThrowIfNull(block);
        if (ReferenceEquals(block, this))
            throw new ArgumentException("The source buffer is this buffer");

        int length = block.Remaining;
        if (length > Remaining)
            throw new BufferOverflowException();

        System.Array.Copy(block.Array, block.ArrayOffset + block.position, Array, ArrayOffset + position, length);
        block.position += length;
        position += length;
    }

    public void Put(byte[] source, int offset, int length)
    {
        if (IsReadOnly)
            throw new NotSupportedException();
        ArgumentNullException.ThrowIfNull(source);
        if (offset < 0 || length < 0 || offset > source.Length - length)
            throw new IndexOutOfRangeException();
        if (length > Remaining)
            throw new BufferOverflowException();

        System.Array.Copy(source, offset, Array, ArrayOffset + position, length);
        position += length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ByteBuffer Put(byte value)
    {
        WriteRelative(value);
        return this;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutShort(int index, short value)
    {
        WriteAbsolute(index, Ordered(value));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutShort(short value)
    {
        WriteRelative(Ordered(value));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutLong(long value)
    {
        WriteRelative(Ordered(value));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ByteBuffer PutInt(int value)
    {
        WriteRelative(Ordered(value));
        return this;
    }

    public ByteBuffer AsReadOnlyBuffer()
    {
        return new ByteBuffer(Array, ArrayOffset, Capacity, true)
        {
            position = position,
            limit = limit
        };
    }

    public SingleBuffer AsFloatBuffer()
    {
        return new SingleBuffer(
                new ByteBuffer(Array, ArrayOffset + position, Remaining, IsReadOnly)
                {
                    position = 0,
                    limit = Remaining,
                    order = order
                }
        );
    }

    public ShortBuffer AsShortBuffer()
    {
        return new ShortBuffer(
                new ByteBuffer(Array, ArrayOffset + position, Remaining, IsReadOnly)
                {
                    position = 0,
                    limit = Remaining,
                    order = order
                }
        );
    }

    public LongBuffer AsLongBuffer()
    {
        return new LongBuffer(
                new ByteBuffer(Array, ArrayOffset + position, Remaining, IsReadOnly)
                {
                    position = 0,
                    limit = Remaining,
                    order = order
                }
        );
    }

    public IntBuffer AsIntBuffer()
    {
        return new IntBuffer(
                new ByteBuffer(Array, ArrayOffset + position, Remaining, IsReadOnly)
                {
                    position = 0,
                    limit = Remaining,
                    order = order
                }
        );
    }

    public void Clear()
    {
        position = 0;
        limit = Capacity;
    }

    public ByteBuffer Flip()
    {
        limit = position;
        position = 0;
        return this;
    }

    public void Rewind()
    {
        position = 0;
    }

    internal void Get<T>(T[] destination, int offset, int length, int destElemSize)
    {
        int byteLength = length * destElemSize;
        int newPosition = GetAndAssertIndex(position, byteLength);

        System.Buffer.BlockCopy(Array, ArrayOffset + position, destination, offset * destElemSize, byteLength);

        position = newPosition;
    }

    internal void Put<T>(T[] src, int offset, int length, int destElemSize)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        int byteLength = length * destElemSize;
        int newPosition = position + byteLength;
        if (newPosition < 0)
            throw new ArgumentOutOfRangeException(nameof(Position));
        if (newPosition > limit)
            throw new BufferOverflowException();

        System.Buffer.BlockCopy(src, offset * destElemSize, Array, ArrayOffset + position, byteLength);

        position = newPosition;
    }

    public void Dispose()
    {
        if (pooled)
        {
            pool.Return(Array, true);
        }
    }
}

using J2N.IO;
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace Special;


public class ByteBuffer: IDisposable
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
    public ByteBuffer(byte[] bytes, int length, bool pooled)
    {
        IsReadOnly = false;
        Array = bytes;
        ArrayOffset = 0;
        Capacity = length;
        limit = length;
        this.pooled = pooled;
    }
    public ByteBuffer(byte[] bytes, int bytesOffset, int bytesLimit, bool isReadOnly = false)
    {
        IsReadOnly = isReadOnly;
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
        var hash = new HashCode();
        hash.AddBytes(Rest);
        return hash.ToHashCode();
    }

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
    public readonly bool HasArray = true;

    public static ByteBuffer Allocate(int byteSize)
    {
        return new ByteBuffer(pool.Rent(byteSize), byteSize, true);
    }

    public static ByteBuffer Wrap(byte[] bytes)
    {
        return new ByteBuffer(bytes, bytes.Length, false);
    }

    public static ByteBuffer Wrap(byte[] array, int startIndex, int length)
    {
        return new ByteBuffer(array, 0, array.Length)
        {
            position = startIndex,
            limit = startIndex + length
        };
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Get()
    {
        if (position > limit)
        {
            throw new BufferUnderflowException();
        }
        return Array[ArrayOffset + position++];
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Get(int index)
    {
        if ((uint)index >= (uint)limit)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return Array[ArrayOffset + index];
    }

    public void Get(byte[] destination)
    {
        Get(destination, 0, destination.Length);
    }

    public void Get(byte[] destination, int offset, int length)
    {
        if (length > Remaining)
            throw new BufferUnderflowException();

        System.Array.Copy(Array, ArrayOffset + position, destination, offset, length);
        position += length;
    }
    public void Get(int excindex, byte[] destination, int offset, int length)
    {
        if (excindex < 0)
            throw new BufferUnderflowException();

        System.Array.Copy(Array, ArrayOffset + excindex, destination, offset, length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetInt()
    {
        int newPosition = GetAndAssertIndex(position, sizeof(int));

        int baseOffset = ArrayOffset + position;
        int result = order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt32LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt32BigEndian(Array.AsSpan(baseOffset));
        position = newPosition;
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetInt(int index)
    {
        GetAndAssertIndex(index, sizeof(int));

        int baseOffset = ArrayOffset + index;
        return order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt32LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt32BigEndian(Array.AsSpan(baseOffset));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short GetShort()
    {
        int newPosition = GetAndAssertIndex(position, sizeof(short));

        int baseOffset = ArrayOffset + position;
        short result = order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt16LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt16BigEndian(Array.AsSpan(baseOffset));
        position = newPosition;
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short GetShort(int index)
    {
        GetAndAssertIndex(index, sizeof(short));

        int baseOffset = ArrayOffset + index;
        return order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt16LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt16BigEndian(Array.AsSpan(baseOffset));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetLong()
    {
        int newPosition = GetAndAssertIndex(position, sizeof(long));

        int baseOffset = ArrayOffset + position;
        long result = order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt64LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt64BigEndian(Array.AsSpan(baseOffset));
        position = newPosition;
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetLong(int index)
    {
        GetAndAssertIndex(index, sizeof(long));
        
        int baseOffset = ArrayOffset + index;
        return order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadInt64LittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadInt64BigEndian(Array.AsSpan(baseOffset));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float GetFloat(int index)
    {
        GetAndAssertIndex(index, sizeof(float));

        int baseOffset = ArrayOffset + index;
        return order == ByteOrder.LittleEndian
            ? BinaryPrimitives.ReadSingleLittleEndian(Array.AsSpan(baseOffset))
            : BinaryPrimitives.ReadSingleBigEndian(Array.AsSpan(baseOffset));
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
        if (IsReadOnly)
            throw new NotSupportedException();

        int newPosition = GetAndAssertIndex(position, sizeof(float));

        int baseOffset = ArrayOffset + position;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteSingleLittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteSingleBigEndian(Array.AsSpan(baseOffset), value);
        position = newPosition;
        return this;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutFloat(int index, float value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        GetAndAssertIndex(index, sizeof(float));

        int baseOffset = ArrayOffset + index;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteSingleLittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteSingleBigEndian(Array.AsSpan(baseOffset), value);
    }

    public void Put(ByteBuffer block)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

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

        if (length > Remaining)
            throw new BufferOverflowException();

        System.Array.Copy(source, offset, Array, ArrayOffset + position, length);
        position += length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ByteBuffer Put(byte value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        if (position == limit)
        {
            throw new BufferOverflowException();
        }
        Array[ArrayOffset + position++] = value;
        return this;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutShort(int index, short value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        GetAndAssertIndex(index, sizeof(short));

        int baseOffset = ArrayOffset + index;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteInt16LittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteInt16BigEndian(Array.AsSpan(baseOffset), value);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutShort(short value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        int newPosition = GetAndAssertIndex(position, sizeof(short));

        int baseOffset = ArrayOffset + position;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteInt16LittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteInt16BigEndian(Array.AsSpan(baseOffset), value);
        position = newPosition;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutLong(long value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        int newPosition = GetAndAssertIndex(position, sizeof(long));

        int baseOffset = ArrayOffset + position;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteInt64LittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteInt64BigEndian(Array.AsSpan(baseOffset), value);
        position = newPosition;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ByteBuffer PutInt(int value)
    {
        if (IsReadOnly)
            throw new NotSupportedException();

        int newPosition = GetAndAssertIndex(position, sizeof(int));

        int baseOffset = ArrayOffset + position;
        if (order == ByteOrder.LittleEndian)
            BinaryPrimitives.WriteInt32LittleEndian(Array.AsSpan(baseOffset), value);
        else
            BinaryPrimitives.WriteInt32BigEndian(Array.AsSpan(baseOffset), value);
        position = newPosition;
        return this;
    }
    public Special.ByteBuffer AsReadOnlyBuffer()
    {
        return new ByteBuffer(Array, ArrayOffset, Capacity, true)
        {
            position = position,
            limit = limit
        };
    }

    public Special.SingleBuffer AsFloatBuffer()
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
    public Special.ShortBuffer AsShortBuffer()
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
    public Special.LongBuffer AsLongBuffer()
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
    public Special.IntBuffer AsIntBuffer()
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
        int newPosition = GetAndAssertIndex(position, byteLength);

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

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Lucene.Support;

public class LongBuffer
{
    private readonly ByteBuffer? buffer;
    private readonly long[]? backingArray;
    private int arrayPos;
    private readonly int arrayLimit;

    public LongBuffer(ByteBuffer buffer)
    {
        this.buffer = buffer;
    }

    private LongBuffer(long[] backingArray)
    {
        this.backingArray = backingArray;
        arrayLimit = backingArray.Length;
    }

    private int LimitInLongs => backingArray is not null ? arrayLimit : buffer!.Limit / sizeof(long);

    public int Position
    {
        get { return backingArray is not null ? arrayPos : buffer!.Position / sizeof(long); }
        set
        {
            if ((uint)value > (uint)LimitInLongs)
                throw new ArgumentException();
            if (backingArray is not null)
                arrayPos = value;
            else
                buffer!.Position = value * sizeof(long);
        }
    }

    public int Remaining
    {
        get { return backingArray is not null ? arrayLimit - arrayPos : buffer!.Remaining / sizeof(long); }
    }

    private long GetAt(int index)
    {
        return backingArray is not null
            ? backingArray[arrayPos + index]
            : buffer!.GetLong(buffer.Position + index * sizeof(long));
    }

    public void Get(long[] destination, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (offset < 0 || length < 0 || offset > destination.Length - length)
            throw new IndexOutOfRangeException();
        if (length > Remaining)
            throw new BufferUnderflowException();
        if (length == 0)
            return;

        if (backingArray is not null)
        {
            Array.Copy(backingArray, arrayPos, destination, offset, length);
            arrayPos += length;
            return;
        }

        if (buffer!.Order == ByteOrder.LittleEndian)
        {
            System.Buffer.BlockCopy(buffer.Array, buffer.ArrayOffset + buffer.Position, destination, offset * sizeof(long), length * sizeof(long));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < length; i++)
                destination[offset + i] = BinaryPrimitives.ReadInt64BigEndian(span.Slice(i * sizeof(long), sizeof(long)));
        }
        buffer.Position += length * sizeof(long);
    }

    public void Put(long[] src)
    {
        ArgumentNullException.ThrowIfNull(src);
        if (backingArray is not null)
        {
            if (src.Length > Remaining)
                throw new BufferOverflowException();
            Array.Copy(src, 0, backingArray, arrayPos, src.Length);
            arrayPos += src.Length;
            return;
        }

        if (buffer!.IsReadOnly)
            throw new NotSupportedException();
        if (src.Length > Remaining)
            throw new BufferOverflowException();
        if (src.Length == 0)
            return;

        if (buffer.Order == ByteOrder.LittleEndian)
        {
            MemoryMarshal.AsBytes(src.AsSpan()).CopyTo(buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position, src.Length * sizeof(long)));
        }
        else
        {
            var span = buffer.Array.AsSpan(buffer.ArrayOffset + buffer.Position);
            for (int i = 0; i < src.Length; i++)
                BinaryPrimitives.WriteInt64BigEndian(span.Slice(i * sizeof(long), sizeof(long)), src[i]);
        }
        buffer.Position += src.Length * sizeof(long);
    }

    public void Put(int bOffset, long[] src, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(src);
        if (buffer is not null && buffer.IsReadOnly)
            throw new NotSupportedException();
        if (offset < 0 || length < 0 || offset > src.Length - length || bOffset < 0 || length > LimitInLongs - bOffset)
            throw new IndexOutOfRangeException();
        if (length == 0)
            return;

        if (backingArray is not null)
        {
            Array.Copy(src, offset, backingArray, bOffset, length);
            return;
        }

        var target = buffer!.Array.AsSpan(buffer.ArrayOffset, buffer.Limit / sizeof(long) * sizeof(long));
        if (buffer.Order == ByteOrder.LittleEndian)
        {
            MemoryMarshal.AsBytes(src.AsSpan(offset, length)).CopyTo(target.Slice(bOffset * sizeof(long), length * sizeof(long)));
            return;
        }
        for (int i = 0; i < length; i++)
            BinaryPrimitives.WriteInt64BigEndian(target.Slice((bOffset + i) * sizeof(long), sizeof(long)), src[offset + i]);
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not LongBuffer other)
            return false;
        int remaining = Remaining;
        if (remaining != other.Remaining)
            return false;
        for (int i = 0; i < remaining; i++)
        {
            if (GetAt(i) != other.GetAt(i))
                return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        int h = 1;
        for (int i = Remaining - 1; i >= 0; i--)
            h = unchecked(31 * h + (int)GetAt(i));
        return h;
    }

    public override string ToString()
    {
        int cap = LimitInLongs;
        return $"{GetType().FullName}[pos={Position} lim={cap} cap={cap}]";
    }

    public static LongBuffer Wrap(long[] src)
    {
        ArgumentNullException.ThrowIfNull(src);
        return new LongBuffer(src);
    }
}

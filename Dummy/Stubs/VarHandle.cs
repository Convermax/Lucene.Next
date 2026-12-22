
using J2N.IO;
using System.Buffers.Binary;

namespace J2N;
public class VarHandle
{
    private Type type;
    private ByteOrder order;

    public VarHandle(Type type, ByteOrder order)
    {
        this.type = type;
        this.order = order;
    }

    public object Get(byte[] buffer, int limit)
    {
        if(type == typeof(int[])&& order == ByteOrder.LittleEndian)
        {
           return BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(int[]) && order == ByteOrder.BigEndian)
        {
            return BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(long[]) && order == ByteOrder.LittleEndian)
        {
            return BinaryPrimitives.ReadInt64LittleEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(long[]) && order == ByteOrder.BigEndian)
        {
            return BinaryPrimitives.ReadInt64BigEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(short[]) && order == ByteOrder.BigEndian)
        {
            return BinaryPrimitives.ReadInt16BigEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(short[]) && order == ByteOrder.LittleEndian)
        {
            return BinaryPrimitives.ReadInt16LittleEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(float[]) && order == ByteOrder.LittleEndian)
        {
            return BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(float[]) && order == ByteOrder.BigEndian)
        {
            return BinaryPrimitives.ReadSingleBigEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(double[]) && order == ByteOrder.LittleEndian)
        {
            return BinaryPrimitives.ReadDoubleLittleEndian(buffer.AsSpan(limit));
        }
        if (type == typeof(double[]) && order == ByteOrder.BigEndian)
        {
            return BinaryPrimitives.ReadDoubleBigEndian(buffer.AsSpan(limit));
        }
        throw new NotImplementedException();
    }

    public void Set(byte[] buffer, int limit, long i)
    {
        if (type == typeof(int[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(long[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(long[]) && order == ByteOrder.BigEndian)
        {
            BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(limit), i);
            return;
        }
        throw new NotImplementedException();
    }
    public void Set(byte[] buffer, int limit, float i)
    {
        if (type == typeof(float[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(float[]) && order == ByteOrder.BigEndian)
        {
            BinaryPrimitives.WriteSingleBigEndian(buffer.AsSpan(limit), i);
            return;
        }
        throw new NotImplementedException();
    }

    public void Set(byte[] buffer, int limit, double i)
    {
        if (type == typeof(double[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteDoubleLittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(double[]) && order == ByteOrder.BigEndian)
        {
            BinaryPrimitives.WriteDoubleBigEndian(buffer.AsSpan(limit), i);
            return;
        }
        throw new NotImplementedException();
    }

    public void Set(byte[] buffer, int limit, short i)
    {
        if (type == typeof(short[]) && order == ByteOrder.BigEndian)
        {
            BinaryPrimitives.WriteInt16BigEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(short[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        throw new NotImplementedException();
    }
    public void Set(byte[] buffer, int limit, int i)
    {
        if (type == typeof(int[]) && order == ByteOrder.LittleEndian)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(limit), i);
            return;
        }
        if (type == typeof(int[]) && order == ByteOrder.BigEndian)
        {
            BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(limit), i);
            return;
        }
        throw new NotImplementedException();
    }
}
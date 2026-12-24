namespace Lucene.Support;

public class ShortUtils
{
    public static int ReverseBytes(short v)
    {
        return System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(v);
    }

    public static int ToUnsignedInt(short v)
    {
        return unchecked((int)unchecked((uint)(v & 0xffff)));
    }

    public static ulong ToUnsignedLong(short v)
    {
        return unchecked((ulong)(v & 0xffffL));
    }
}

namespace Lucene.Support;

/// <summary>Which kind of value to read from a MemorySegment, always little-endian: the ported code asks for no other order</summary>
public class ValueLayout
{
    public static readonly OfByte JavaByte = new();
    public static readonly OfShort JavaShortUnaligned = new();
    public static readonly OfInt JavaIntUnaligned = new();
    public static readonly OfLong JavaLongUnaligned = new();
    public static readonly OfFloat JavaFloatUnaligned = new();

    private static T Check<T>(T layout, ByteOrder order) => order == ByteOrder.LittleEndian ? layout : throw new NotSupportedException("only little-endian");

    public class OfByte : ValueLayout;

    public class OfShort : ValueLayout
    {
        public OfShort WithOrder(ByteOrder order) => Check(this, order);
    }

    public class OfInt : ValueLayout
    {
        public OfInt WithOrder(ByteOrder order) => Check(this, order);
    }

    public class OfLong : ValueLayout
    {
        public OfLong WithOrder(ByteOrder order) => Check(this, order);
    }

    public class OfFloat : ValueLayout
    {
        public OfFloat WithOrder(ByteOrder order) => Check(this, order);
    }
}

using J2N.IO;

namespace System;
public class ValueLayout
{
    public static OfByte JAVA_BYTE { get; set; }
    public static OfShort JAVA_SHORT_UNALIGNED { get; set; }
    public static OfInt JAVA_INT_UNALIGNED { get; set; }
    public static OfLong JAVA_LONG_UNALIGNED { get; set; }
    public static OfFloat JAVA_FLOAT_UNALIGNED { get; set; }

    public class OfByte: ValueLayout
    {
        public OfByte WithOrder(ByteOrder littleEndian)
        {
            throw new NotImplementedException();
        }
    }

    public class OfShort : ValueLayout
    {
        public OfShort WithOrder(ByteOrder littleEndian)
        {
            throw new NotImplementedException();
        }
    }

    public class OfInt : ValueLayout
    {
        public OfInt WithOrder(ByteOrder littleEndian)
        {
            throw new NotImplementedException();
        }
    }

    public class OfLong : ValueLayout
    {
        public OfLong WithOrder(ByteOrder littleEndian)
        {
            throw new NotImplementedException();
        }
    }

    public class OfFloat : ValueLayout
    {
        public OfFloat WithOrder(ByteOrder littleEndian)
        {
            throw new NotImplementedException();
        }
    }
}
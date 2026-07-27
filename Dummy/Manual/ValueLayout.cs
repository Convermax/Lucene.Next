using J2N.IO;

namespace System;
public class ValueLayout
{
    public ByteOrder order;

    public static OfByte JAVA_BYTE { get; set; } = new OfByte();
    public static OfShort JAVA_SHORT_UNALIGNED { get; set; } = new OfShort();
    public static OfInt JAVA_INT_UNALIGNED { get; set; } = new OfInt();
    public static OfLong JAVA_LONG_UNALIGNED { get; set; } = new OfLong();
    public static OfFloat JAVA_FLOAT_UNALIGNED { get; set; } = new OfFloat();

    public class OfByte: ValueLayout
    {

        public OfByte WithOrder(ByteOrder order)
        {
            this.order = order;
            return this;
        }
    }

    public class OfShort : ValueLayout
    {
        public OfShort WithOrder(ByteOrder order)
        {
            this.order = order;
            return this;
        }
    }

    public class OfInt : ValueLayout
    {
        public OfInt WithOrder(ByteOrder order)
        {
            this.order = order;
            return this;
        }
    }

    public class OfLong : ValueLayout
    {
        public OfLong WithOrder(ByteOrder order)
        {
            this.order = order;
            return this;
        }
    }

    public class OfFloat : ValueLayout
    {
        public OfFloat WithOrder(ByteOrder order)
        {
            this.order = order;
            return this;
        }
    }
}
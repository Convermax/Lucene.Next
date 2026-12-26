namespace Lucene.Support;

public static class JavaUtils
{
    public static ByteBuffer Order(this ByteBuffer buf, ByteOrder order)
    {
        buf.Order = order;
        return buf;
    }
}

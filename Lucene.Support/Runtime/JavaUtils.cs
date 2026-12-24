namespace Lucene.Support;

public static class JavaUtils
{
    public static int CompareTo(this ICharSequence left, string right)
    {
        int lim = Math.Min(left.Length, right.Length);
        for (int i = 0; i < lim; i++)
        {
            char c1 = left[i];
            char c2 = right[i];
            if (c1 != c2)
                return c1 - c2;
        }
        return left.Length - right.Length;
    }

    public static ByteBuffer Order(this ByteBuffer buf, ByteOrder order)
    {
        buf.Order = order;
        return buf;
    }
}

using J2N.IO;
using J2N.Text;

namespace J2N;

public static class J2NUtils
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

    public static Special.ByteBuffer Order(this Special.ByteBuffer buf, ByteOrder order)
    {
        buf.Order = order;
        return buf;
    }
}

namespace Lucene.Util;

public abstract class LongValues
{
    /// <summary>
    /// An instance that returns the provided value.
    /// </summary>
    public static readonly LongValues IDENTITY = new AnonymousLongValues();
    private sealed class AnonymousLongValues : LongValues
    {
        public override long Get(long index)
        {
            return index;
        }
    }

    public static readonly LongValues ZEROES = new AnonymousLongValues1();
    private sealed class AnonymousLongValues1 : LongValues
    {
        public override long Get(long index)
        {
            return 0;
        }
    }

    /// <summary>
    /// Get value at <code>index</code>.
    /// </summary>
    public abstract long Get(long index);
    public long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}

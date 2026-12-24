namespace Lucene.Util;

public abstract class LongValues
{
    /// <summary>
    /// An instance that returns the provided value.
    /// </summary>
    public static readonly LongValues IDENTITY = new AnonymousLuceneUtilLongValues();
    private sealed class AnonymousLuceneUtilLongValues : LongValues
    {
        public override long Get(long index)
        {
            return index;
        }
    }

    public static readonly LongValues ZEROES = new AnonymousLuceneUtilLongValues1();
    private sealed class AnonymousLuceneUtilLongValues1 : LongValues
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

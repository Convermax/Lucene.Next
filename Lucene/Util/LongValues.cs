namespace Lucene.Util;

public abstract class LongValues
{
    /// <summary>
    /// An instance that returns the provided value.
    /// </summary>
    public static readonly Lucene.Util.LongValues IDENTITY = new AnonymousLuceneUtilLongValues();
    private sealed class AnonymousLuceneUtilLongValues : Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return index;
        }
    }

    public static readonly Lucene.Util.LongValues ZEROES = new AnonymousLuceneUtilLongValues1();
    private sealed class AnonymousLuceneUtilLongValues1 : Lucene.Util.LongValues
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

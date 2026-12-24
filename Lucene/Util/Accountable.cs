namespace Lucene.Util;

public interface Accountable
{
    /// <summary>
    /// Returns an estimate of the JVM heap memory used by this object in bytes. The method name uses
    /// "ram" for historical reasons; only JVM heap memory should be reported. Off-heap resources such
    /// as memory-mapped files or native direct buffers should not be included. Negative values are
    /// illegal.
    /// </summary>
    long RamBytesUsed();
    /// <summary>
    /// Returns nested resources of this class. The result should be a point-in-time snapshot (to avoid
    /// race conditions).
    /// </summary>
    /// <remarks>@seeAccountables</remarks>
    ICollection<Accountable> GetChildResources()
    {
        return Collections.EmptyList<Accountable>();
    }

    /// <summary>
    /// An accountable that always returns 0
    /// </summary>
    internal static Accountable NULL_ACCOUNTABLE = new AnonymousAccountable(() => 0);

    private class AnonymousAccountable : Accountable
    {
        private Func<int> value;

        public AnonymousAccountable(Func<int> value)
        {
            this.value = value;
        }

        public long RamBytesUsed()
        {
            return value();
        }
    }
}

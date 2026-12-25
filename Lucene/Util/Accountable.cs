namespace Lucene.Util;

/// <summary>
/// <para>
/// An object whose JVM heap memory usage can be computed.
/// </para>
/// <para>
/// Implementations should only account for memory allocated on the Java heap (i.e. memory managed
/// by the JVM garbage collector). Off-heap resources such as memory-mapped files or native direct
/// buffers should not be included; those should be tracked separately if needed (see e.g. <c>Lucene.Codecs.KnnVectorsReader.GetOffHeapByteSize</c>).
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IAccountable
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
    /// <seealso cref="Accountables"/>
    ICollection<IAccountable> GetChildResources()
    {
        return Collections.EmptyList<IAccountable>();
    }

    /// <summary>
    /// An accountable that always returns 0
    /// </summary>
    internal static IAccountable NULL_ACCOUNTABLE = new AnonymousAccountable(() => 0);

    private class AnonymousAccountable : IAccountable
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

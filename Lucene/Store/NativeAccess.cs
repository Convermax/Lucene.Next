using Lucene.Util;

namespace Lucene.Store;

internal abstract class NativeAccess
{
    /// <summary>
    /// Invoke the <c>madvise</c> call for the given <see cref="MemorySegment"/>.
    /// </summary>
    public abstract void Madvise(MemorySegment segment, ReadAdvice readAdvice);
    /// <summary>
    /// Invoke the <c>madvise</c> call for the given <see cref="MemorySegment"/> with <c>MADV_WILLNEED</c>.
    /// </summary>
    public abstract void MadviseWillNeed(MemorySegment segment);
    /// <summary>
    /// Returns native page size.
    /// </summary>
    public abstract int PageSize { get; }
    /// <summary>
    /// Return the NativeAccess instance for this platform. At the moment we only support Linux and
    /// MacOS.
    /// </summary>
    public static Optional<NativeAccess> Implementation
    {
        get
        {
            if (Constants.Linux || Constants.MacOsX)
            {
                return PosixNativeAccess.Instance;
            }

            return Optional<NativeAccess>.Empty();
        }
    }
}

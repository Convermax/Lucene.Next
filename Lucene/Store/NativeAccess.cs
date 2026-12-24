using J2N;
using Lucene.Util;

namespace Lucene.Store;

internal abstract class NativeAccess
{
    /// <summary>
    /// Invoke the {@code madvise} call for the given {@link MemorySegment}.
    /// </summary>
    public abstract void Madvise(MemorySegment segment, ReadAdvice readAdvice);
    /// <summary>
    /// Invoke the {@code madvise} call for the given {@link MemorySegment} with {@code MADV_WILLNEED}.
    /// </summary>
    public abstract void MadviseWillNeed(MemorySegment segment);
    /// <summary>
    /// Returns native page size.
    /// </summary>
    public abstract int GetPageSize();
    /// <summary>
    /// Return the NativeAccess instance for this platform. At the moment we only support Linux and
    /// MacOS.
    /// </summary>
    public static Optional<NativeAccess> GetImplementation()
    {
        if (Constants.LINUX || Constants.MAC_OS_X)
        {
            return PosixNativeAccess.GetInstance();
        }

        return Optional<NativeAccess>.Empty();
    }
}

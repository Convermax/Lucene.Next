using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A holder of lazily-allocated, shared scratch buffers owned by <see cref="IndexingChain"/> and provided
/// to per-field writers that need transient buffers during indexing.
/// </para>
/// <para>
/// Because <see cref="IndexingChain"/> (and the <see cref="DocumentsWriterPerThread"/> it belongs to) indexes
/// documents single-threadedly, these buffers are safe to reuse across all writers within the same
/// chain. Callers must treat each buffer as transient scratch: fill it, drain it within the same
/// call, and not retain a reference across calls.
/// </para>
/// </summary>
internal sealed class SharedIndexingScratch
{
    /// <summary>
    /// Size in bytes of the shared byte scratch buffer.
    /// </summary>
    internal static readonly int BYTES_SCRATCH_SIZE = 4 * 1024;
    /// <summary>
    /// Number of ints in the shared int scratch buffer (4 KB).
    /// </summary>
    internal static readonly int INTS_SCRATCH_SIZE = 1024;
    private readonly Counter bytesUsed;
    private byte[] bytesScratchBuffer;
    private int[] intsScratchBuffer;
    internal SharedIndexingScratch(Counter bytesUsed)
    {
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// <para>
    /// Returns the shared byte scratch buffer, allocating it on the first call and tracking its RAM
    /// via the <see cref="Counter"/> supplied at construction.
    /// </para>
    /// <para>
    /// Callers must treat the returned array as transient scratch.
    /// </para>
    /// </summary>
    internal byte[] BytesScratch()
    {
        if (bytesScratchBuffer == null)
        {
            bytesScratchBuffer = new byte[BYTES_SCRATCH_SIZE];
            bytesUsed.AddAndGet(BYTES_SCRATCH_SIZE);
        }

        return bytesScratchBuffer;
    }

    /// <summary>
    /// <para>
    /// Returns the shared int scratch buffer, allocating it on the first call and tracking its RAM via
    /// the <see cref="Counter"/> supplied at construction.
    /// </para>
    /// <para>
    /// Callers must treat the returned array as transient scratch.
    /// </para>
    /// </summary>
    internal int[] IntsScratch()
    {
        if (intsScratchBuffer == null)
        {
            intsScratchBuffer = new int[INTS_SCRATCH_SIZE];
            bytesUsed.AddAndGet((long)INTS_SCRATCH_SIZE * sizeof(int));
        }

        return intsScratchBuffer;
    }
}

namespace Lucene.Util;

/// <summary>
/// A pool for int blocks similar to <see cref="ByteBlockPool"/>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class IntBlockPool
{
    public static readonly int INT_BLOCK_SHIFT = 13;
    public static readonly int INT_BLOCK_SIZE = 1 << INT_BLOCK_SHIFT;
    public static readonly int INT_BLOCK_MASK = INT_BLOCK_SIZE - 1;
    /// <summary>
    /// Abstract class for allocating and freeing int blocks.
    /// </summary>
    public abstract class Allocator
    {
        internal readonly int blockSize;
        protected Allocator(int blockSize)
        {
            this.blockSize = blockSize;
        }

        public abstract void RecycleIntBlocks(int[][] blocks, int start, int end);
        public virtual int[] GetIntBlock()
        {
            return new int[blockSize];
        }
    }

    /// <summary>
    /// A simple <see cref="Allocator"/> that never recycles.
    /// </summary>
    public sealed class DirectAllocator : Allocator
    {
        /// <summary>
        /// Creates a new <see cref="DirectAllocator"/> with a default block size
        /// </summary>
        public DirectAllocator() : base(INT_BLOCK_SIZE)
        {
        }

        public override void RecycleIntBlocks(int[][] blocks, int start, int end)
        {
        }
    }

    /// <summary>
    /// array of buffers currently used in the pool. Buffers are allocated if needed don't modify this
    /// outside of this class
    /// </summary>
    public int[][] buffers = new int[10][];
    /// <summary>
    /// index into the buffers array pointing to the current buffer used as the head
    /// </summary>
    private int bufferUpto = -1;
    /// <summary>
    /// Pointer to the current position in head buffer
    /// </summary>
    public int intUpto = INT_BLOCK_SIZE;
    /// <summary>
    /// Current head buffer
    /// </summary>
    public int[] buffer;
    /// <summary>
    /// Current head offset
    /// </summary>
    public int intOffset = -INT_BLOCK_SIZE;
    private readonly Allocator allocator;
    /// <summary>
    /// Creates a new <see cref="Lucene.Util.IntBlockPool"/> with a default <see cref="Allocator"/>.
    /// </summary>
    /// <seealso cref="Lucene.Util.IntBlockPool.NextBuffer()"/>
    public IntBlockPool() : this(new DirectAllocator())
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Util.IntBlockPool"/> with the given <see cref="Allocator"/>.
    /// </summary>
    /// <seealso cref="Lucene.Util.IntBlockPool.NextBuffer()"/>
    public IntBlockPool(Allocator allocator)
    {
        this.allocator = allocator;
    }

    /// <summary>
    /// Expert: Resets the pool to its initial state, while optionally reusing the first buffer.
    /// Buffers that are not reused are reclaimed by <see cref="Lucene.Util.ByteBlockPool.Allocator.RecycleByteBlocks(byte[][], int, int)"/>. Buffers can be filled with
    /// zeros before recycling them. This is useful if a slice pool works on top of this int pool and
    /// relies on the buffers being filled with zeros to find the non-zero end of slices.
    /// </summary>
    /// <param name="zeroFillBuffers">if <c>true</c> the buffers are filled with <c>0</c>.</param>
    /// <param name="reuseFirst">if <c>true</c> the first buffer will be reused and calling <see cref="Lucene.Util.IntBlockPool.NextBuffer()"/> is not needed after reset iff the block pool was used before ie.
    ///     <see cref="Lucene.Util.IntBlockPool.NextBuffer()"/> was called before.</param>
    public virtual void Reset(bool zeroFillBuffers, bool reuseFirst)
    {
        if (bufferUpto != -1)
        {
            if (zeroFillBuffers)
            {
                for (int i = 0; i < bufferUpto; i++)
                {
                    // Fully zero fill buffers that we fully used
                    Arrays.Fill(buffers[i], 0);
                }

                // Partial zero fill the final buffer
                Arrays.Fill(buffers[bufferUpto], 0, intUpto, 0);
            }

            if (bufferUpto > 0 || !reuseFirst)
            {
                int offset = reuseFirst ? 1 : 0;
                // Recycle all but the first buffer
                allocator.RecycleIntBlocks(buffers, offset, 1 + bufferUpto);
                Arrays.Fill(buffers, offset, bufferUpto + 1, null);
            }

            if (reuseFirst)
            {
                // Re-use the first buffer
                bufferUpto = 0;
                intUpto = 0;
                intOffset = 0;
                buffer = buffers[0];
            }
            else
            {
                bufferUpto = -1;
                intUpto = INT_BLOCK_SIZE;
                intOffset = -INT_BLOCK_SIZE;
                buffer = null;
            }
        }
    }

    /// <summary>
    /// Advances the pool to its next buffer. This method should be called once after the constructor
    /// to initialize the pool. In contrast to the constructor a <see cref="Lucene.Util.IntBlockPool.Reset(bool, bool)"/> call will advance the pool to its first buffer immediately.
    /// </summary>
    public virtual void NextBuffer()
    {
        if (1 + bufferUpto == buffers.Length)
        {
            int[][] newBuffers = new int[(int)(buffers.Length * 1.5)][];
            Array.Copy(buffers, 0, newBuffers, 0, buffers.Length);
            buffers = newBuffers;
        }

        buffer = buffers[1 + bufferUpto] = allocator.GetIntBlock();
        bufferUpto++;
        intUpto = 0;
        intOffset = checked(intOffset + INT_BLOCK_SIZE);
    }
}

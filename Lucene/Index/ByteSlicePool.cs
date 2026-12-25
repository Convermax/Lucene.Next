using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Class that Posting and PostingVector use to write interleaved byte streams into shared fixed-size
/// byte[] arrays. The idea is to allocate slices of increasing lengths. For example, the first slice
/// is 5 bytes, the next slice is 14, etc. We start by writing our bytes into the first 5 bytes. When
/// we hit the end of the slice, we allocate the next slice and then write the address of the new
/// slice into the last 4 bytes of the previous slice (the "forwarding address").
/// </para>
/// <para>
/// Each slice is filled with 0's initially, and we mark the end with a non-zero byte. This way
/// the methods that are writing into the slice don't need to record its length and instead allocate
/// a new slice once they hit a non-zero byte.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class ByteSlicePool
{
    /// <summary>
    /// The underlying structure consists of fixed-size blocks. We overlay variable-length slices on
    /// top. Each slice is contiguous in memory, i.e. it does not straddle multiple blocks.
    /// </summary>
    public readonly ByteBlockPool Pool;
    /// <summary>
    /// An array holding the level sizes for byte slices. The first slice is 5 bytes, the second is 14,
    /// and so on.
    /// </summary>
    public static readonly int[] LevelSizeArray = new[]
    {
        5,
        14,
        20,
        30,
        40,
        40,
        80,
        80,
        120,
        200
    };
    /// <summary>
    /// <para>
    /// An array holding indexes for the <see cref="LevelSizeArray"/>, to quickly navigate to the next
    /// slice level. These are encoded on 4 bits in the slice, so the values in this array should be
    /// less than 16.
    /// </para>
    /// <para>
    /// <c>NextLevelArray[x] == x + 1</c>, except for the last element, where <c>NextLevelArray[x] == x</c>, pointing at the maximum slice size.
    /// </para>
    /// </summary>
    public static readonly int[] NextLevelArray = new[]
    {
        1,
        2,
        3,
        4,
        5,
        6,
        7,
        8,
        9,
        9
    };
    /// <summary>
    /// The first level size for new slices.
    /// </summary>
    public static readonly int FirstLevelSize = LevelSizeArray[0];
    public ByteSlicePool(ByteBlockPool pool)
    {
        this.Pool = pool;
    }

    /// <summary>
    /// Allocates a new slice with the given size and level 0.
    /// </summary>
    /// <returns>the position where the slice starts</returns>
    public int NewSlice(int size)
    {
        if (size > ByteBlockPool.ByteBlockSize)
        {
            throw new ArgumentException("Slice size " + size + " should be less than the block size " + ByteBlockPool.ByteBlockSize);
        }

        if (Pool.ByteUpto > ByteBlockPool.ByteBlockSize - size)
        {
            Pool.NextBuffer();
        }

        int upto = Pool.ByteUpto;
        Pool.ByteUpto += size;
        // This codifies level 0.
        Pool.Buffer[Pool.ByteUpto - 1] = 16;
        return upto;
    }

    /// <summary>
    /// Creates a new byte slice in continuation of the provided slice and return its offset into the
    /// pool.
    /// </summary>
    /// <param name = "slice">the current slice</param>
    /// <param name = "upto">the offset into the current slice, which is expected to point to the last byte of
    ///     the slice</param>
    /// <returns>the new slice's offset in the pool</returns>
    public int AllocSlice(byte[] slice, int upto)
    {
        return AllocKnownSizeSlice(slice, upto) >> 8;
    }

    /// <summary>
    /// Create a new byte slice in continuation of the provided slice and return its length and offset
    /// into the pool.
    /// </summary>
    /// <param name = "slice">the current slice</param>
    /// <param name = "upto">the offset into the current slice, which is expected to point to the last byte of
    ///     the slice</param>
    /// <returns>the new slice's length on the lower 8 bits and the offset into the pool on the other 24
    ///     bits</returns>
    public int AllocKnownSizeSlice(byte[] slice, int upto)
    {
        // The last 4 bits codify the level.
        int level = slice[upto] & 15;
        int newLevel = NextLevelArray[level];
        int newSize = LevelSizeArray[newLevel];
        // Maybe allocate another block
        if (Pool.ByteUpto > ByteBlockPool.ByteBlockSize - newSize)
        {
            Pool.NextBuffer();
        }

        int newUpto = Pool.ByteUpto;
        int offset = newUpto + Pool.ByteOffset;
        Pool.ByteUpto += newSize;
        // Copy forward the past 3 bytes (which we are about to overwrite with the forwarding address).
        // We actually copy 4 bytes at once since VarHandles make it cheap.
        int past3Bytes = ((int)BitUtil.VhLeInt.Get(slice, upto - 3)) & 0xFFFFFF;
        // Ensure we're not changing the content of `buffer` by setting 4 bytes instead of 3. This
        // should never happen since the next `newSize` bytes must be equal to 0.
        if (Asserts.Enabled && !(Pool.Buffer[newUpto + 3] == 0))
            throw new InvalidOperationException("pool.buffer[newUpto+3]==0");
        BitUtil.VhLeInt.Set(Pool.Buffer, newUpto, past3Bytes);
        // Write forwarding address at end of last slice:
        BitUtil.VhLeInt.Set(slice, upto - 3, offset);
        // Write new level:
        Pool.Buffer[Pool.ByteUpto - 1] = (byte)(16 | newLevel);
        return ((newUpto + 3) << 8) | (newSize - 3);
    }
}

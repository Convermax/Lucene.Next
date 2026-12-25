using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// IndexInput that knows how to read the byte slices written by Posting and PostingVector. We read
/// the bytes in each slice until we hit the end of that slice at which point we read the forwarding
/// address of the next slice and then jump to it.
/// </summary>
internal sealed class ByteSliceReader : DataInput
{
    internal ByteBlockPool pool;
    internal int bufferUpto;
    internal byte[] buffer;
    public int upto;
    internal int limit;
    internal int level;
    public int bufferOffset;
    public int endIndex;
    public void Init(ByteBlockPool pool, int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(endIndex - startIndex >= 0))
            throw new InvalidOperationException("endIndex-startIndex>=0");
        if (Asserts.Enabled && !(startIndex >= 0))
            throw new InvalidOperationException("startIndex>=0");
        if (Asserts.Enabled && !(endIndex >= 0))
            throw new InvalidOperationException("endIndex>=0");
        this.pool = pool;
        this.endIndex = endIndex;
        level = 0;
        bufferUpto = startIndex / ByteBlockPool.ByteBlockSize;
        bufferOffset = bufferUpto * ByteBlockPool.ByteBlockSize;
        buffer = pool.GetBuffer(bufferUpto);
        upto = startIndex & ByteBlockPool.ByteBlockMask;
        int firstSize = ByteSlicePool.LevelSizeArray[0];
        // Ahead of Java: #17162, startIndex + firstSize can be more than an int holds
        if (endIndex - startIndex <= firstSize)
        {
            // There is only this one slice to read
            limit = endIndex & ByteBlockPool.ByteBlockMask;
        }
        else
            limit = upto + firstSize - 4;
    }

    public bool Eof()
    {
        if (Asserts.Enabled && !(upto + bufferOffset <= endIndex))
            throw new InvalidOperationException("upto+bufferOffset<=endIndex");
        return upto + bufferOffset == endIndex;
    }

    public override byte ReadByte()
    {
        if (Asserts.Enabled && !(!Eof()))
            throw new InvalidOperationException("!Eof()");
        if (Asserts.Enabled && !(upto <= limit))
            throw new InvalidOperationException("upto<=limit");
        if (upto == limit)
            NextSlice();
        return buffer[upto++];
    }

    public long WriteTo(DataOutput @out)
    {
        long size = 0;
        while (true)
        {
            if (limit + bufferOffset == endIndex)
            {
                if (Asserts.Enabled && !(endIndex - bufferOffset >= upto))
                    throw new InvalidOperationException("endIndex-bufferOffset>=upto");
                @out.WriteBytes(buffer, upto, limit - upto);
                size += limit - upto;
                break;
            }
            else
            {
                @out.WriteBytes(buffer, upto, limit - upto);
                size += limit - upto;
                NextSlice();
            }
        }

        return size;
    }

    public void NextSlice()
    {
        // Skip to our next slice
        int nextIndex = (int)BitUtil.VhLeInt.Get(buffer, limit);
        level = ByteSlicePool.NextLevelArray[level];
        int newSize = ByteSlicePool.LevelSizeArray[level];
        bufferUpto = nextIndex / ByteBlockPool.ByteBlockSize;
        bufferOffset = bufferUpto * ByteBlockPool.ByteBlockSize;
        buffer = pool.GetBuffer(bufferUpto);
        upto = nextIndex & ByteBlockPool.ByteBlockMask;
        // Ahead of Java: #17162, as above
        if (endIndex - nextIndex <= newSize)
        {
            // We are advancing to the final slice
            if (Asserts.Enabled && !(endIndex - nextIndex > 0))
                throw new InvalidOperationException("endIndex-nextIndex>0");
            limit = endIndex - bufferOffset;
        }
        else
        {
            // This is not the final slice (subtract 4 for the
            // forwarding address at the end of this new slice)
            limit = upto + newSize - 4;
        }
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        while (len > 0)
        {
            int numLeft = limit - upto;
            if (numLeft < len)
            {
                // Read entire slice
                Array.Copy(buffer, upto, b, offset, numLeft);
                offset += numLeft;
                len -= numLeft;
                NextSlice();
            }
            else
            {
                // This slice is the last one
                Array.Copy(buffer, upto, b, offset, len);
                upto += len;
                break;
            }
        }
    }

    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        while (numBytes > 0)
        {
            int numLeft = limit - upto;
            if (numLeft < numBytes)
            {
                numBytes -= numLeft;
                NextSlice();
            }
            else
            {
                upto += (int)numBytes;
                break;
            }
        }
    }
}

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
    public int Upto;
    internal int limit;
    internal int level;
    public int BufferOffset;
    public int EndIndex;
    public void Init(ByteBlockPool pool, int startIndex, int endIndex)
    {
        if (Asserts.Enabled && !(endIndex - startIndex >= 0))
            throw new InvalidOperationException("endIndex-startIndex>=0");
        if (Asserts.Enabled && !(startIndex >= 0))
            throw new InvalidOperationException("startIndex>=0");
        if (Asserts.Enabled && !(endIndex >= 0))
            throw new InvalidOperationException("endIndex>=0");
        this.pool = pool;
        this.EndIndex = endIndex;
        level = 0;
        bufferUpto = startIndex / ByteBlockPool.ByteBlockSize;
        BufferOffset = bufferUpto * ByteBlockPool.ByteBlockSize;
        buffer = pool.GetBuffer(bufferUpto);
        Upto = startIndex & ByteBlockPool.ByteBlockMask;
        int firstSize = ByteSlicePool.LevelSizeArray[0];
        // Ahead of Java: #17162, startIndex + firstSize can be more than an int holds
        if (endIndex - startIndex <= firstSize)
        {
            // There is only this one slice to read
            limit = endIndex & ByteBlockPool.ByteBlockMask;
        }
        else
            limit = Upto + firstSize - 4;
    }

    public bool Eof
    {
        get
        {
            if (Asserts.Enabled && !(Upto + BufferOffset <= EndIndex))
                throw new InvalidOperationException("upto+bufferOffset<=endIndex");
            return Upto + BufferOffset == EndIndex;
        }
    }

    public override byte ReadByte()
    {
        if (Asserts.Enabled && !(!Eof))
            throw new InvalidOperationException("!Eof()");
        if (Asserts.Enabled && !(Upto <= limit))
            throw new InvalidOperationException("upto<=limit");
        if (Upto == limit)
            NextSlice();
        return buffer[Upto++];
    }

    public long WriteTo(DataOutput @out)
    {
        long size = 0;
        while (true)
        {
            if (limit + BufferOffset == EndIndex)
            {
                if (Asserts.Enabled && !(EndIndex - BufferOffset >= Upto))
                    throw new InvalidOperationException("endIndex-bufferOffset>=upto");
                @out.WriteBytes(buffer, Upto, limit - Upto);
                size += limit - Upto;
                break;
            }
            else
            {
                @out.WriteBytes(buffer, Upto, limit - Upto);
                size += limit - Upto;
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
        BufferOffset = bufferUpto * ByteBlockPool.ByteBlockSize;
        buffer = pool.GetBuffer(bufferUpto);
        Upto = nextIndex & ByteBlockPool.ByteBlockMask;
        // Ahead of Java: #17162, as above
        if (EndIndex - nextIndex <= newSize)
        {
            // We are advancing to the final slice
            if (Asserts.Enabled && !(EndIndex - nextIndex > 0))
                throw new InvalidOperationException("endIndex-nextIndex>0");
            limit = EndIndex - BufferOffset;
        }
        else
        {
            // This is not the final slice (subtract 4 for the
            // forwarding address at the end of this new slice)
            limit = Upto + newSize - 4;
        }
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        while (len > 0)
        {
            int numLeft = limit - Upto;
            if (numLeft < len)
            {
                // Read entire slice
                Array.Copy(buffer, Upto, b, offset, numLeft);
                offset += numLeft;
                len -= numLeft;
                NextSlice();
            }
            else
            {
                // This slice is the last one
                Array.Copy(buffer, Upto, b, offset, len);
                Upto += len;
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
            int numLeft = limit - Upto;
            if (numLeft < numBytes)
            {
                numBytes -= numLeft;
                NextSlice();
            }
            else
            {
                Upto += (int)numBytes;
                break;
            }
        }
    }
}

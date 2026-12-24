namespace Lucene.Util.Fst;

/// <summary>
/// Reads in reverse from a ByteBlockPool.
/// </summary>
internal sealed class ByteBlockPoolReverseBytesReader : FST.BytesReader
{
    private readonly ByteBlockPool buf;
    // the difference between the FST node address and the hash table copied node address
    private long posDelta;
    private long pos;
    public ByteBlockPoolReverseBytesReader(ByteBlockPool buf)
    {
        this.buf = buf;
    }

    public override byte ReadByte()
    {
        return buf.ReadByte(pos--);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        for (int i = 0; i < len; i++)
        {
            b[offset + i] = buf.ReadByte(pos--);
        }
    }

    public override void SkipBytes(long numBytes)
    {
        pos -= numBytes;
    }

    public override long GetPosition()
    {
        return pos + posDelta;
    }

    public override void SetPosition(long pos)
    {
        this.pos = pos - posDelta;
    }

    public void SetPosDelta(long posDelta)
    {
        this.posDelta = posDelta;
    }
}

namespace Lucene.Util.Fst;

/// <summary>
/// Reads in reverse from a single byte[].
/// </summary>
internal sealed class ReverseBytesReader : FST.BytesReader
{
    private readonly byte[] bytes;
    private int pos;
    public ReverseBytesReader(byte[] bytes)
    {
        this.bytes = bytes;
    }

    public override byte ReadByte()
    {
        return bytes[pos--];
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        for (int i = 0; i < len; i++)
        {
            b[offset + i] = bytes[pos--];
        }
    }

    public override void SkipBytes(long count)
    {
        pos -= (int)count;
    }

    public override long GetPosition()
    {
        return pos;
    }

    public override void SetPosition(long pos)
    {
        this.pos = (int)pos;
    }
}

using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// Implements reverse read from a RandomAccessInput.
/// </summary>
internal sealed class ReverseRandomAccessReader : FST.BytesReader
{
    private readonly IRandomAccessInput @in;
    private long pos;
    public ReverseRandomAccessReader(IRandomAccessInput @in)
    {
        this.@in = @in;
    }

    public override byte ReadByte()
    {
        return @in.ReadByte(pos--);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        int i = offset, end = offset + len;
        while (i < end)
        {
            b[i++] = @in.ReadByte(pos--);
        }
    }

    public override void SkipBytes(long count)
    {
        pos -= count;
    }

    public override long GetPosition()
    {
        return pos;
    }

    public override void SetPosition(long pos)
    {
        this.pos = pos;
    }
}

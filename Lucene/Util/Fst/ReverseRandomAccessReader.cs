using Lucene.Store;

namespace Lucene.Util.Fst;

/// <summary>
/// Implements reverse read from a RandomAccessInput.
/// </summary>
internal sealed class ReverseRandomAccessReader : FST.BytesReader
{
    private readonly IRandomAccessInput @in;
    private long pos;
    // An arc is a few bytes, which are read one by one towards the beginning of the file, and to ask the file for one costs as much as for
    // all of them. These are the last ones that it was asked for: windowLength bytes from windowStart on
    private readonly byte[] window = new byte[64];
    private long windowStart;
    private int windowLength;

    public ReverseRandomAccessReader(IRandomAccessInput @in)
    {
        this.@in = @in;
    }

    public override byte ReadByte()
    {
        long at = pos--;
        ulong index = (ulong)(at - windowStart);
        return index < (uint)windowLength ? window[index] : Fill(at);
    }

    private byte Fill(long at)
    {
        long start = Math.Max(0, at - window.Length + 1);
        int length = (int)(at - start) + 1;
        windowLength = 0; // nothing is valid if the read fails
        @in.ReadBytes(start, window, 0, length);
        windowStart = start;
        windowLength = length;
        return window[length - 1];
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        // as they lie in the file, and then the other way round
        pos -= len;
        @in.ReadBytes(pos + 1, b, offset, len);
        b.AsSpan(offset, len).Reverse();
    }

    public override void SkipBytes(long count)
    {
        pos -= count;
    }

    public override long Position
    {
        get => pos;
        set => this.pos = value;
    }
}

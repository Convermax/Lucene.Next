namespace Lucene.Store;

/// <summary>
/// A <see cref="DataInput"/> wrapping a plain <see cref="Stream"/>.
/// </summary>
public class InputStreamDataInput : DataInput, IDisposable
{
    private readonly Stream @is;
    public InputStreamDataInput(Stream @is)
    {
        this.@is = @is;
    }

    public override byte ReadByte()
    {
        int v = @is.Read();
        if (v == -1)
            throw new EndOfStreamException();
        return (byte)v;
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        while (len > 0)
        {
            int cnt = @is.Read(b, offset, len);
            if (cnt < 0)
            {
                // Partially read the input, but no more data available in the stream.
                throw new EndOfStreamException();
            }

            len -= cnt;
            offset += cnt;
        }
    }

    public virtual void Dispose()
    {
        @is.Dispose();
    }

    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        long skipped = @is.Skip(numBytes);
        if (Asserts.Enabled && !(skipped <= numBytes))
            throw new InvalidOperationException("skipped<=numBytes");
        if (skipped < numBytes)
        {
            throw new EndOfStreamException();
        }
    }
}

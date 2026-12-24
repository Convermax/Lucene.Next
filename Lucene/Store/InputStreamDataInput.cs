using J2N;

namespace Lucene.Store;

public class InputStreamDataInput : Lucene.Store.DataInput, IDisposable
{
    private readonly System.IO.Stream @is;
    public InputStreamDataInput(System.IO.Stream @is)
    {
        this.@is = @is;
    }

    public override byte ReadByte()
    {
        int v = @is.Read();
        if (v == -1)
            throw new System.IO.EndOfStreamException();
        return (byte)(v);
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        while (len > 0)
        {
            int cnt = @is.Read(b, offset, len);
            if (cnt < 0)
            {
                // Partially read the input, but no more data available in the stream.
                throw new System.IO.EndOfStreamException();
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
            throw new System.IO.EndOfStreamException();
        }
    }
}

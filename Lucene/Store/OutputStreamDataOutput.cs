namespace Lucene.Store;

/// <summary>
/// A <see cref="DataOutput"/> wrapping a plain <see cref="Stream"/>.
/// </summary>
public class OutputStreamDataOutput : DataOutput, IDisposable
{
    private readonly Stream os;
    public OutputStreamDataOutput(Stream os)
    {
        this.os = os;
    }

    public override void WriteByte(byte b)
    {
        os.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        os.Write(b, offset, length);
    }

    public virtual void Dispose()
    {
        os.Dispose();
    }
}

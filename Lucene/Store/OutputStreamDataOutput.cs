namespace Lucene.Store;

public class OutputStreamDataOutput : Lucene.Store.DataOutput, IDisposable
{
    private readonly System.IO.Stream os;
    public OutputStreamDataOutput(System.IO.Stream os)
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

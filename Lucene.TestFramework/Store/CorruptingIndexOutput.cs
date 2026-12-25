using Lucene.Store;

namespace Lucene.Tests.Store;

public class CorruptingIndexOutput : FilterIndexOutput
{
    internal readonly Directory dir;
    internal readonly long byteToCorrupt;
    private bool closed;
    public CorruptingIndexOutput(Directory dir, long byteToCorrupt, IndexOutput @out) : base("CorruptingIndexOutput(" + @out + ")", @out.Name, @out)
    {
        this.dir = dir;
        this.byteToCorrupt = byteToCorrupt;
    }

    public override string Name => @out.Name;

    public override void Dispose()
    {
        if (closed == false)
        {
            @out.Dispose();
            // NOTE: must corrupt after file is closed, because if we corrupt "inlined" (as bytes are
            // being written) the checksum sees the wrong
            // bytes and is "correct"!!
            CorruptFile();
            closed = true;
        }
    }

    protected virtual void CorruptFile()
    {
        // Now corrupt the specified byte:
        string newTempName;
        using (IndexOutput tmpOut = dir.CreateTempOutput("tmp", "tmp", IOContext.Default))
        using (IndexInput @in = dir.OpenInput(@out.Name, IOContext.Default))
        {
            newTempName = tmpOut.Name;
            if (byteToCorrupt >= @in.Length)
            {
                throw new ArgumentException("byteToCorrupt=" + byteToCorrupt + " but file \"" + @out.Name + "\" is only length=" + @in.Length);
            }

            tmpOut.CopyBytes(@in, byteToCorrupt);
            // Flip the 0th bit:
            tmpOut.WriteByte((byte)(@in.ReadByte() ^ 1));
            tmpOut.CopyBytes(@in, @in.Length - byteToCorrupt - 1);
        }

        // Delete original and copy corrupt version back:
        dir.DeleteFile(@out.Name);
        dir.CopyFrom(dir, newTempName, @out.Name, IOContext.Default);
        dir.DeleteFile(newTempName);
    }

    public override long Checksum => @out.Checksum ^ 1;

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            WriteByte(b[offset + i]);
        }
    }
}

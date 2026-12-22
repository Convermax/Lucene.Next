using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class DummyBufferedStream:Stream
{
    private Stream @out;
    private int size;
    protected volatile byte[] buf;
    protected int count = 0;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get; set; }

    public DummyBufferedStream(Stream @out, int size)
    {
        this.@out = @out;
        this.buf = new byte[size];
    }

    public virtual void Write(int b)
    {
        var bytes = new byte[] { (byte)(uint)b };
        this.Write(bytes, 0, bytes.Length);
    }


    public override void Flush()
    {
        if(this.count > 0)
        {
            @out.Write(this.buf, 0, this.count);
            this.count = 0;
        }
        @out.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
        //if(this.count == 0)
        //{
        //    this.count = @out.Read(this.buf, 0, this.buf.Length);
        //    if (this.count == 0)
        //        return 0;
        //    if (this.count < this.buf.Length)
        //    {
        //        var newBuf = new byte[this.count];
        //        Array.Copy(this.buf, newBuf, this.count);
        //        this.buf = newBuf;
        //    }
        //}
        //var willRead = Math.Min(this.count, count);
        //Array.Copy(this.buf, this.buf.Length - this.count, buffer, offset, willRead);
        //var didRead = willRead;
        //this.count -= willRead;
        //count -= willRead;
        //offset += willRead;
        //if (count > 0)
        //    didRead += @out.Read(buf, offset, count);
        //return didRead;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        if(count + this.count >= buf.Length)
        {
            @out.Write(this.buf, 0, this.count);
            this.count = 0;
        }
        if(count > buf.Length)
        {
            @out.Write(buffer, offset, count);
            return;
        }
        Array.Copy(buffer, offset, this.buf, this.count, count);
        this.count += count;
    }

    protected override void Dispose(bool disposing)
    {
        @out.Dispose();
        base.Dispose(disposing);
    }

    public byte[] ReadNBytes(int v)
    {
        throw new NotImplementedException();
    }
}


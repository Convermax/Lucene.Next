using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummyBufferedStream:MemoryStream
{
    private Stream @out;
    private int size;
    protected volatile byte[] buf;
    protected int count;

    public DummyBufferedStream(Stream @out, int size)
    {
        this.@out = @out;
        this.size = size;
    }

    public virtual void Write(int b)
    {
        throw new NotImplementedException();
    }

    public new void Flush()
    {
        throw new NotImplementedException();
    }
}


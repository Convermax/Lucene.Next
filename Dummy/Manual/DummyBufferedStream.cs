using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummyBufferedStream
{
    private Stream @out;
    private int size;

    public DummyBufferedStream(Stream @out, int size)
    {
        this.@out = @out;
        this.size = size;
    }
}


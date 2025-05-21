using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
public class OutputStreamDataOutput : Org.Apache.Lucene.Store.DataOutput, IDisposable
{
    private readonly System.IO.Stream os;
    public OutputStreamDataOutput(System.IO.Stream os)
    {
        this.os = os;
    }

    public override void WriteByte(byte b)
    {
        os.Write(b);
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
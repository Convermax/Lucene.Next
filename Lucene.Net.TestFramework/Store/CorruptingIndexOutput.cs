using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Store;
public class CorruptingIndexOutput : FilterIndexOutput
{
    internal readonly Org.Apache.Lucene.Store.Directory dir;
    internal readonly long byteToCorrupt;
    private bool closed;
    public CorruptingIndexOutput(Org.Apache.Lucene.Store.Directory dir, long byteToCorrupt, Org.Apache.Lucene.Store.IndexOutput @out) : base("CorruptingIndexOutput(" + @out + ")", @out.GetName(), @out)
    {
        this.dir = dir;
        this.byteToCorrupt = byteToCorrupt;
    }

    public override string GetName()
    {
        return @out.GetName();
    }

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
        // Now corrupt the specfied byte:
        string newTempName;
        using (Org.Apache.Lucene.Store.IndexOutput tmpOut = dir.CreateTempOutput("tmp", "tmp", IOContext.DEFAULT))
        using (IndexInput @in = dir.OpenInput(@out.GetName(), IOContext.DEFAULT))
        {
            newTempName = tmpOut.GetName();
            if (byteToCorrupt >= @in.Length())
            {
                throw new ArgumentException("byteToCorrupt=" + byteToCorrupt + " but file \"" + @out.GetName() + "\" is only length=" + @in.Length());
            }

            tmpOut.CopyBytes(@in, byteToCorrupt);
            // Flip the 0th bit:
            tmpOut.WriteByte((byte)((@in.ReadByte() ^ 1)));
            tmpOut.CopyBytes(@in, @in.Length() - byteToCorrupt - 1);
        }

        // Delete original and copy corrupt version back:
        dir.DeleteFile(@out.GetName());
        dir.CopyFrom(dir, newTempName, @out.GetName(), IOContext.DEFAULT);
        dir.DeleteFile(newTempName);
    }

    public override long GetChecksum()
    {
        return @out.GetChecksum() ^ 1;
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            WriteByte(b[offset + i]);
        }
    }
}
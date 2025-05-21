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
public class BufferedChecksumIndexInput : Org.Apache.Lucene.Store.ChecksumIndexInput
{
    internal readonly IndexInput main;
    internal readonly Checksum digest;
    /// <summary>
    /// Creates a new BufferedChecksumIndexInput
    /// </summary>
    public BufferedChecksumIndexInput(IndexInput main) : base("BufferedChecksumIndexInput(" + main + ")")
    {
        this.main = main;
        this.digest = new BufferedChecksum(new CRC32());
    }

    public override byte ReadByte()
    {
        byte b = main.ReadByte();
        digest.Update(b);
        return b;
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        main.ReadBytes(b, offset, len);
        digest.Update(b, offset, len);
    }

    public override long GetChecksum()
    {
        return digest.GetValue();
    }

    public override void Dispose()
    {
        main.Dispose();
    }

    public override long GetFilePointer()
    {
        return main.GetFilePointer();
    }

    public override long Length()
    {
        return main.Length();
    }

    public override IndexInput Clone()
    {
        throw new NotSupportedException();
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length)
    {
        throw new NotSupportedException();
    }
}
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Analysis;
public class MockReaderWrapper : System.IO.TextReader, IDisposable
{
    private readonly System.IO.TextReader @in;
    private readonly Random random;
    private int excAtChar = -1;
    private int readSoFar;
    private bool throwExcNext;
    public MockReaderWrapper(Random random, System.IO.TextReader @in)
    {
        this.@in = @in;
        this.random = random;
    }

    /// <summary>
    /// Throw an exception after reading this many chars.
    /// </summary>
    public virtual void ThrowExcAfterChar(int charUpto)
    {
        excAtChar = charUpto;
        // You should only call this on init!:
        if (Asserts.Enabled && !(readSoFar == 0))
            throw new InvalidOperationException("readSoFar==0");
    }

    public virtual void ThrowExcNext()
    {
        throwExcNext = true;
    }

    public new virtual void Dispose()
    {
        base.Dispose();
        @in.Dispose();
    }
    public override int Read()
    {
        if (throwExcNext || (excAtChar != -1 && readSoFar >= excAtChar))
        {
            throw new Exception("fake exception now!");
        }

        var c = @in.Read();
        readSoFar += 1;
        return c;
    }


    public override int Read(char[] cbuf, int off, int len)
    {
        if (throwExcNext || (excAtChar != -1 && readSoFar >= excAtChar))
        {
            throw new Exception("fake exception now!");
        }

        int read;
        int realLen;
        if (len == 1)
        {
            realLen = 1;
        }
        else
        {
            // Spoon-feed: intentionally maybe return less than
            // the consumer asked for
            realLen = TestUtil.NextInt(random, 1, len);
        }

        if (excAtChar != -1)
        {
            int left = excAtChar - readSoFar;
            if (Asserts.Enabled && !(left != 0))
                throw new InvalidOperationException("left!=0");
            read = @in.Read(cbuf, off, Math.Min(realLen, left));
            if (Asserts.Enabled && !(read != -1))
                throw new InvalidOperationException("read!=-1");
            readSoFar += read;
        }
        else
        {
            read = @in.Read(cbuf, off, realLen);
        }

        return read;
    }

    public virtual bool MarkSupported()
    {
        return false;
    }

    public virtual bool Ready()
    {
        return false;
    }

    public static bool IsMyEvilException(Exception t)
    {
        return (t is Exception) && "fake exception now!".Equals(t.GetMessage());
    }
}
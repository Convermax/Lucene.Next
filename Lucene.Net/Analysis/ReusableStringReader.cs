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

namespace Lucene.Analysis;
internal sealed class ReusableStringReader : System.IO.TextReader
{
    private int pos = 0, size = 0;
    private string s = null;
    internal void SetValue(string s)
    {
        this.s = s;
        this.size = s.Length;
        this.pos = 0;
    }

    public override int Read()
    {
        if (pos < size)
        {
            return s.CharAt(pos++);
        }
        else
        {
            s = null;
            return -1;
        }
    }

    public override int Read(char[] c, int off, int len)
    {
        if (pos < size)
        {
            len = Math.Min(len, size - pos);
            s.GetChars(pos, pos + len, c, off);
            pos += len;
            return len;
        }
        else
        {
            s = null;
            return -1;
        }
    }

    public new void Dispose()
    {
        // this prevents NPE when reading after close!
        pos = size;
        s = null;
    }

    internal int Read(CharBuffer charBuffer)
    {
        throw new NotImplementedException();
    }
}
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
internal sealed class BitsSlice : Bits
{
    private readonly Bits parent;
    private readonly int start;
    private readonly int length;
    // start is inclusive; end is exclusive (length = end-start)
    public BitsSlice(Bits parent, ReaderSlice slice)
    {
        this.parent = parent;
        this.start = slice.Start();
        this.length = slice.length();
        if (!(length >= 0))
            Debug.Fail("length=" + length);
    }

    public bool Get(int doc)
    {
        Objects.CheckIndex(doc, length);
        return parent[doc + start];
    }

    public int Length()
    {
        return length;
    }
}
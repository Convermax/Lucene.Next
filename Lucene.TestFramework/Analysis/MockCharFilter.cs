using Lucene.Analysis;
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
public class MockCharFilter : CharFilter
{
    internal readonly int remainder;
    // for testing only
    public MockCharFilter(System.IO.TextReader @in, int remainder) : base(@in)
    {
        // TODO: instead of fixed remainder... maybe a fixed
        // random seed?
        this.remainder = remainder;
        if (remainder < 0 || remainder >= 10)
        {
            throw new ArgumentException("invalid remainder parameter (must be 0..10): " + remainder);
        }
    }

    // for testing only, uses a remainder of 0
    public MockCharFilter(System.IO.TextReader @in) : this(@in, 0)
    {
    }

    internal int currentOffset = -1;
    internal int delta = 0;
    internal int bufferedCh = -1;
    public override int Read()
    {
        // we have a buffered character, add an offset correction and return it
        if (bufferedCh >= 0)
        {
            int bch = bufferedCh;
            bufferedCh = -1;
            currentOffset++;
            AddOffCorrectMap(currentOffset, delta - 1);
            delta--;
            return bch;
        }

        // otherwise actually read one
        int ch = input.Read();
        if (ch < 0)
            return ch;
        currentOffset++;
        if ((ch % 10) != remainder || Char.IsHighSurrogate((char)(ch)) || Char.IsLowSurrogate((char)(ch)))
        {
            return ch;
        }

        // we will double this character, so buffer it.
        bufferedCh = ch;
        return ch;
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        int numRead = 0;
        for (int i = off; i < off + len; i++)
        {
            int c = Read();
            if (c == -1)
                break;
            cbuf[i] = (char)(c);
            numRead++;
        }

        return numRead;
    }

    protected override int Correct(int currentOff)
    {
        KeyValuePair<int, int>? lastEntry = corrections.LowerEntry(currentOff + 1);
        int ret = lastEntry == null ? currentOff : currentOff + lastEntry.Value.GetValue();
        if (Asserts.Enabled && !(ret >= 0))
            throw new InvalidOperationException("currentOff=" + currentOff + ",diff=" + (ret - currentOff));
        return ret;
    }

    protected virtual void AddOffCorrectMap(int off, int cumulativeDiff)
    {
        corrections.Put(off, cumulativeDiff);
    }

    internal TreeMap<int, int> corrections = new TreeMap<int, int>();
}
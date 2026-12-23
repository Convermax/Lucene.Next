using Lucene.Util;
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

namespace Lucene.Index;
public sealed class MultiBits : Bits
{
    private readonly Bits[] subs;
    // length is 1+subs.length (the last entry has the maxDoc):
    private readonly int[] starts;
    private readonly bool defaultValue;
    private MultiBits(Bits[] subs, int[] starts, bool defaultValue)
    {
        if (Asserts.Enabled && !(starts.Length == 1 + subs.Length))
            throw new InvalidOperationException("starts.length==1+subs.length");
        this.subs = subs;
        this.starts = starts;
        this.defaultValue = defaultValue;
    }

    /// <summary>
    /// Returns a single {@link Bits} instance for this reader, merging live Documents on the fly. This
    /// method will return null if the reader has no deletions.
    /// 
    /// <p><b>NOTE</b>: this is a very slow way to access live docs. For example, each Bits access will
    /// require a binary search. It's better to get the sub-readers and iterate through them yourself.
    /// </summary>
    public static Bits GetLiveDocs(IndexReader reader)
    {
        if (reader.HasDeletions())
        {
            IList<LeafReaderContext> leaves = reader.Leaves();
            int size = leaves.Count;
            if (Asserts.Enabled && !(size > 0))
                throw new InvalidOperationException("A reader with deletions must have at least one leave");
            if (size == 1)
            {
                return leaves[0].Reader().GetLiveDocs();
            }

            Bits[] liveDocs = new Bits[size];
            int[] starts = new int[size + 1];
            for (int i = 0; i < size; i++)
            {
                // record all liveDocs, even if they are null
                LeafReaderContext ctx = leaves[i];
                liveDocs[i] = ctx.Reader().GetLiveDocs();
                starts[i] = ctx.docBase;
            }

            starts[size] = reader.MaxDoc();
            return new MultiBits(liveDocs, starts, true);
        }
        else
        {
            return null;
        }
    }

    private bool CheckLength(int reader, int doc)
    {
        int length = starts[1 + reader] - starts[reader];
        if (Asserts.Enabled && !(doc - starts[reader] < length))
            throw new InvalidOperationException("doc=" + doc + " reader=" + reader + " starts[reader]=" + starts[reader] + " length=" + length);
        return true;
    }

    public bool Get(int doc)
    {
        int reader = ReaderUtil.SubIndex(doc, starts);
        if (Asserts.Enabled && !(reader != -1))
            throw new InvalidOperationException("reader!=-1");
        Bits bits = subs[reader];
        if (bits == null)
        {
            return defaultValue;
        }
        else
        {
            if (Asserts.Enabled && !(CheckLength(reader, doc)))
                throw new InvalidOperationException("CheckLength(reader,doc)");
            return bits[doc - starts[reader]];
        }
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append(subs.Length).Append(" subs: ");
        for (int i = 0; i < subs.Length; i++)
        {
            if (i != 0)
            {
                b.Append("; ");
            }

            if (subs[i] == null)
            {
                b.Append("s=").Append(starts[i]).Append(" l=null");
            }
            else
            {
                b.Append("s=").Append(starts[i]).Append(" l=").Append(subs[i].Length()).Append(" b=").Append(subs[i]);
            }
        }

        b.Append(" end=").Append(starts[subs.Length]);
        return b.ToString();
    }

    public int Length()
    {
        return starts[starts.Length - 1];
    }
}
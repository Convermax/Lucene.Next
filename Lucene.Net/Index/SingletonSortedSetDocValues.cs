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
internal sealed class SingletonSortedSetDocValues : SortedSetDocValues
{
    private readonly SortedDocValues @in;
    private long ord;
    /// <summary>
    /// Creates a multi-valued view over the provided SortedDocValues
    /// </summary>
    public SingletonSortedSetDocValues(SortedDocValues @in)
    {
        if (@in.DocID() != -1)
        {
            throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID());
        }

        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped {@link SortedDocValues}
    /// </summary>
    public SortedDocValues GetSortedDocValues()
    {
        if (@in.DocID() != -1)
        {
            throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID());
        }

        return @in;
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override long NextOrd()
    {
        return ord;
    }

    public override int DocValueCount()
    {
        return 1;
    }

    public override int NextDoc()
    {
        int docID = @in.NextDoc();
        if (docID != NO_MORE_DOCS)
        {
            ord = @in.OrdValue();
        }

        return docID;
    }

    public override int Advance(int target)
    {
        int docID = @in.Advance(target);
        if (docID != NO_MORE_DOCS)
        {
            ord = @in.OrdValue();
        }

        return docID;
    }

    public override bool AdvanceExact(int target)
    {
        if (@in.AdvanceExact(target))
        {
            ord = @in.OrdValue();
            return true;
        }

        return false;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        @in.IntoBitSet(upTo, bitSet, offset);
    }

    public override int DocIDRunEnd()
    {
        return @in.DocIDRunEnd();
    }

    public override BytesRef LookupOrd(long ord)
    {
        // cast is ok: single-valued cannot exceed int.MaxValue
        return @in.LookupOrd((int)(ord));
    }

    public override long GetValueCount()
    {
        return @in.GetValueCount();
    }

    public override long LookupTerm(BytesRef key)
    {
        return @in.LookupTerm(key);
    }

    public override Lucene.Index.TermsEnum TermsEnum()
    {
        return @in.TermsEnum();
    }

    public override long Cost()
    {
        return @in.Cost();
    }
}
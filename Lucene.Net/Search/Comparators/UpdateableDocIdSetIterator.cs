using Lucene.Search;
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

namespace Lucene.Search.Comparators;
internal sealed class UpdateableDocIdSetIterator : AbstractDocIdSetIterator
{
    private DocIdSetIterator @in = DocIdSetIterator.Empty();
    /// <summary>
    /// Update the wrapped {@link DocIdSetIterator}. It doesn't need to be positioned on the same doc
    /// ID as this iterator.
    /// </summary>
    internal void Update(DocIdSetIterator iterator)
    {
        this.@in = Objects.RequireNonNull(iterator);
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        int curDoc = @in.DocID();
        if (curDoc < target)
        {
            curDoc = @in.Advance(target);
        }

        return this.doc = curDoc;
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        // #update may have been just called
        if (@in.DocID() < doc)
        {
            @in.Advance(doc);
        }

        @in.IntoBitSet(upTo, bitSet, offset);
        doc = @in.DocID();
    }

    public override int DocIDRunEnd()
    {
        // #update may have been just called
        if (@in.DocID() < doc)
        {
            @in.Advance(doc);
        }

        if (@in.DocID() == doc)
        {
            return @in.DocIDRunEnd();
        }
        else
        {
            return base.DocIDRunEnd();
        }
    }
}
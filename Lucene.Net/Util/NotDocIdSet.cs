using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util;
public sealed class NotDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(NotDocIdSet));
    private readonly int maxDoc;
    private readonly DocIdSet @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public NotDocIdSet(int maxDoc, DocIdSet @in)
    {
        this.maxDoc = maxDoc;
        this.@in = @in;
    }

    public override Bits Bits()
    {
        Bits inBits = @in.Bits();
        if (inBits == null)
        {
            return null;
        }

        return new AnonymousBits(inBits);
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return !inBits[index];
        }

        public int Length()
        {
            return inBits.Length();
        }

        private readonly Bits inBits;
        public AnonymousBits(Bits inBits)
        {
            this.inBits = inBits;
        }
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + @in.RamBytesUsed();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        DocIdSetIterator inIterator = @in.GetEnumerator();
        return new AnonymousDocIdSetIterator(this, inIterator);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        internal int doc = -1;
        internal int nextSkippedDoc = -1;
        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            doc = target;
            if (doc > nextSkippedDoc)
            {
                nextSkippedDoc = inIterator.Advance(doc);
            }

            while (true)
            {
                if (doc >= this.pclass.maxDoc)
                {
                    return doc = NO_MORE_DOCS;
                }

                if (!(doc <= nextSkippedDoc))
                    Debug.Fail("doc<=nextSkippedDoc");
                if (doc != nextSkippedDoc)
                {
                    return doc;
                }

                doc += 1;
                nextSkippedDoc = inIterator.NextDoc();
            }
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            // even if there are few docs in this set, iterating over all documents
            // costs O(maxDoc) in all cases
            return this.pclass.maxDoc;
        }

        private readonly NotDocIdSet pclass;
        private readonly DocIdSetIterator inIterator;
        public AnonymousDocIdSetIterator(NotDocIdSet pclass, DocIdSetIterator inIterator)
        {
            this.pclass = pclass;
            this.inIterator = inIterator;
        }
    }
}
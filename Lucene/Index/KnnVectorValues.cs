using Lucene.Document;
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

namespace Lucene.Index;
public abstract class KnnVectorValues
{
    /// <summary>
    /// Return the dimension of the vectors
    /// </summary>
    public abstract int Dimension();
    /// <summary>
    /// Return the number of vectors for this field.
    /// </summary>
    /// <returns>the number of vectors returned by this iterator</returns>
    public abstract int Size();
    /// <summary>
    /// Return the docid of the document indexed with the given vector ordinal. This default
    /// implementation returns the argument and is appropriate for dense values implementations where
    /// every doc has a single value.
    /// </summary>
    public virtual int OrdToDoc(int ord)
    {
        return ord;
    }

    /// <summary>
    /// Prefetches {@code count} consecutive vectors starting at the given ordinal, so that later calls
    /// to read them are more likely to hit memory. Implementations should start the reads and return
    /// without waiting for them, and are free to prefetch fewer vectors than asked for, including none
    /// at all. {@code count} is clamped to the number of vectors remaining after {@code ord}. The
    /// default implementation is a no-op.
    /// </summary>
    /// <param name = "ord">the ordinal of the first vector to prefetch</param>
    /// <param name = "count">how many consecutive vectors to prefetch, starting at {@code ord}</param>
    /// <returns>true if prefetch actually prefetched something, hence the caller can benefit from
    /// deferring the reads</returns>
    public virtual bool Prefetch(int ord, int count)
    {
        return false;
    }

    /// <summary>
    /// Prefetches the provided ordinals. Ordinals that are consecutive in the array are prefetched
    /// together with a single call to {@link #prefetch(int, int)}.
    /// </summary>
    /// <param name = "ordsToPrefetch">a list of ordinals to prefetch</param>
    /// <param name = "numOrds">number of ords to prefetch from ordsToPrefetch array</param>
    public virtual void Prefetch(int[] ordsToPrefetch, int numOrds)
    {
        if (ordsToPrefetch == null)
        {
            return;
        }

        int count = Math.Min(numOrds, ordsToPrefetch.Length);
        if (count <= 1)
        {
            // A single ord is read right after this call, so prefetching it buys no overlap. Callers that
            // do want a lone value loaded ahead of time should call prefetch(ord, 1) directly.
            return;
        }

        int i = 0;
        while (i < count)
        {
            int runStart = i++;
            while (i < count && ordsToPrefetch[i] == ordsToPrefetch[i - 1] + 1)
            {
                i++;
            }

            Prefetch(ordsToPrefetch[runStart], i - runStart);
        }
    }

    /// <summary>
    /// Creates a new copy of this {@link KnnVectorValues}. This is helpful when you need to access
    /// different values at once, to avoid overwriting the underlying vector returned.
    /// </summary>
    public abstract KnnVectorValues Copy();
    /// <summary>
    /// Returns the vector byte length, defaults to dimension multiplied by float byte size
    /// </summary>
    public virtual int GetVectorByteLength()
    {
        return Dimension() * GetEncoding().ByteSize();
    }

    /// <summary>
    /// The vector encoding of these values.
    /// </summary>
    public abstract VectorEncoding GetEncoding();
    /// <summary>
    /// Returns a Bits accepting docs accepted by the argument and having a vector value
    /// </summary>
    public virtual Bits GetAcceptOrds(Bits acceptDocs)
    {
        // FIXME: change default to return acceptDocs and provide this impl
        // somewhere more specialized (in every non-dense impl).
        if (acceptDocs == null)
        {
            return null;
        }

        return new AnonymousBits(this, acceptDocs);
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return acceptDocs[this.pclass.OrdToDoc(index)];
        }

        public int Length()
        {
            return this.pclass.Size();
        }

        private readonly KnnVectorValues pclass;
        private readonly Bits acceptDocs;
        public AnonymousBits(KnnVectorValues pclass, Bits acceptDocs)
        {
            this.pclass = pclass;
            this.acceptDocs = acceptDocs;
        }
    }

    /// <summary>
    /// Returns a new iterator over the documents that have a vector, positioned before the first
    /// document. For values read through a {@link org.apache.lucene.codecs.KnnVectorsReader},
    /// iterators returned by separate calls are independent of each other. Values used while flushing
    /// or merging a segment may support only a single iteration. To read several vectors at once, or
    /// from another thread, use {@link #copy()}.
    /// </summary>
    public virtual DocIndexIterator GetEnumerator()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// A DocIdSetIterator that also provides an index() method tracking a distinct ordinal for a
    /// vector associated with each doc.
    /// </summary>
    public abstract class DocIndexIterator : DocIdSetIterator
    {
        /// <summary>
        /// return the value index (aka "ordinal" or "ord") corresponding to the current doc
        /// </summary>
        public abstract int Index();
    }

    /// <summary>
    /// Creates an iterator for instances where every doc has a value, and the value ordinals are equal
    /// to the docids.
    /// </summary>
    protected virtual DocIndexIterator CreateDenseIterator()
    {
        return new AnonymousDocIndexIterator(this);
    }

    private sealed class AnonymousDocIndexIterator : DocIndexIterator
    {
        internal int doc = -1;
        public override int DocID()
        {
            return doc;
        }

        public override int Index()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (doc >= this.pclass.Size() - 1)
            {
                return doc = NO_MORE_DOCS;
            }
            else
            {
                return ++doc;
            }
        }

        public override int Advance(int target)
        {
            if (target >= this.pclass.Size())
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override long Cost()
        {
            return this.pclass.Size();
        }

        private readonly KnnVectorValues pclass;
        public AnonymousDocIndexIterator(KnnVectorValues pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Creates an iterator from a DocIdSetIterator indicating which docs have values, and for which
    /// ordinals increase monotonically with docid.
    /// </summary>
    protected static DocIndexIterator FromDISI(DocIdSetIterator docsWithField)
    {
        return new AnonymousDocIndexIterator1(docsWithField);
    }

    private sealed class AnonymousDocIndexIterator1 : DocIndexIterator
    {
        internal int ord = -1;
        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override int Index()
        {
            return ord;
        }

        public override int NextDoc()
        {
            if (DocID() == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }

            ord++;
            return docsWithField.NextDoc();
        }

        public override int Advance(int target)
        {
            return docsWithField.Advance(target);
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        private readonly DocIdSetIterator docsWithField;
        public AnonymousDocIndexIterator1(DocIdSetIterator docsWithField)
        {
            this.docsWithField = docsWithField;
        }
    }

    /// <summary>
    /// Creates an iterator from this instance's ordinal-to-docid mapping which must be monotonic
    /// (docid increases when ordinal does).
    /// </summary>
    protected virtual DocIndexIterator CreateSparseIterator()
    {
        return new AnonymousDocIndexIterator2(this);
    }

    private sealed class AnonymousDocIndexIterator2 : DocIndexIterator
    {
        private int ord = -1;
        public override int DocID()
        {
            if (ord == -1)
            {
                return -1;
            }

            if (ord == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }

            return this.pclass.OrdToDoc(ord);
        }

        public override int Index()
        {
            return ord;
        }

        public override int NextDoc()
        {
            if (ord >= this.pclass.Size() - 1)
            {
                ord = NO_MORE_DOCS;
            }
            else
            {
                ++ord;
            }

            return DocID();
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return this.pclass.Size();
        }

        private readonly KnnVectorValues pclass;
        public AnonymousDocIndexIterator2(KnnVectorValues pclass)
        {
            this.pclass = pclass;
        }
    }
}
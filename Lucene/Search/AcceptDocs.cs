using Lucene.Index;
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

namespace Lucene.Search;
public abstract class AcceptDocs
{
    /// <summary>
    /// Random access to the accepted documents.
    /// </summary>
    /// <returns>Bits instance for random access, or null if all documents are accepted</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract Bits Bits();
    /// <summary>
    /// Create a new iterator of accepted docs. There accepted docs already ignore deleted docs.
    /// 
    /// <p><b>NOTE</b>: If you also plan on calling {@link #bits()} or {@link #cost()}, it is
    /// recommended to call these methods before {@link #iterator()} for better performance.
    /// </summary>
    /// <returns>DocIdSetIterator for sequential access</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract DocIdSetIterator GetEnumerator();
    /// <summary>
    /// Return an approximation of the number of accepted documents. This is typically useful to decide
    /// whether to consume these accept docs using random access ({@link #bits()}) or sequential access
    /// ({@link #iterator()}).
    /// 
    /// <p><b>NOTE</b>: This must not be called after {@link #iterator()}.
    /// </summary>
    /// <returns>approximate cost</returns>
    public abstract int Cost();
    /// <summary>
    /// Create AcceptDocs from a {@link Bits} instance representing live documents. A {@code null}
    /// instance is interpreted as matching all documents, like in {@link LeafReader#getLiveDocs()}.
    /// </summary>
    /// <param name = "bits">the Bits instance for random access</param>
    /// <param name = "maxDoc">the number of documents in the reader</param>
    /// <returns>AcceptDocs wrapping the Bits</returns>
    public static AcceptDocs FromLiveDocs(Bits bits, int maxDoc)
    {
        return new BitsAcceptDocs(bits, maxDoc);
    }

    /// <summary>
    /// Create AcceptDocs from an {@link IOSupplier} of {@link DocIdSetIterator}, optionally filtered
    /// by live documents.
    /// </summary>
    /// <param name = "iteratorSupplier">a DocIdSetIterator iterator</param>
    /// <param name = "liveDocs">Bits representing live documents, or {@code null} if no deleted docs.</param>
    /// <param name = "maxDoc">the number of documents in the reader</param>
    /// <returns>AcceptDocs wrapping the iterator</returns>
    public static AcceptDocs FromIteratorSupplier(IOSupplier<DocIdSetIterator> iteratorSupplier, Bits liveDocs, int maxDoc)
    {
        return new DocIdSetIteratorAcceptDocs(iteratorSupplier, liveDocs, maxDoc);
    }

    private static Lucene.Util.BitSet CreateBitSet(DocIdSetIterator iterator, Bits liveDocs, int maxDoc)
    {
        if (liveDocs == null && iterator is BitSetIterator bitSetIterator)
        {
            // If we already have a BitSet and no deletions, reuse the BitSet
            return bitSetIterator.GetBitSet();
        }
        else
        {
            // same as BitSet#of
            int threshold = maxDoc >> 7;
            if (iterator.Cost() >= threshold)
            {
                // take advantage of Disi#intoBitset and Bits#applyMask
                FixedBitSet bitSet = new FixedBitSet(maxDoc);
                bitSet.Or(iterator);
                if (liveDocs != null)
                {
                    liveDocs.ApplyMask(bitSet, 0);
                }

                return bitSet;
            }
            else
            {
                return Lucene.Util.BitSet.Of(AcceptDocs.GetFilteredDocIdSetIterator(iterator, liveDocs), maxDoc); // create a sparse bitset
            }
        }
    }

    /// <summary>
    /// Impl backed by Bits, expected to be somewhat dense, except when a {@link BitSet} is provided,
    /// in which case it's not necessarily dense.
    /// </summary>
    private class BitsAcceptDocs : AcceptDocs
    {
        private readonly Bits bits;
        private readonly int maxDoc;
        internal BitsAcceptDocs(Bits bits, int maxDoc)
        {
            if (bits != null && bits.Length() != maxDoc)
            {
                throw new ArgumentException("Bits length = " + bits.Length() + " != maxDoc = " + maxDoc);
            }

            this.bits = bits;
            if (bits is Lucene.Util.BitSet bitSet)
            {
                this.maxDoc = Objects.RequireNonNull(bitSet).Cardinality();
            }
            else
            {
                this.maxDoc = maxDoc;
            }
        }

        public override Bits Bits()
        {
            return bits;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            if (bits is Lucene.Util.BitSet bitSet)
            {
                return new BitSetIterator(bitSet, maxDoc);
            }

            return AcceptDocs.GetFilteredDocIdSetIterator(DocIdSetIterator.All(maxDoc), bits);
        }

        public override int Cost()
        {
            // We have no better estimate. This should be ok in practice since background merges should
            // keep the number of deletes under control (< 20% by default).
            return maxDoc;
        }
    }

    /// <summary>
    /// Impl backed by a {@link DocIdSetIterator}, which lazily creates a {@link BitSet} if {@link
    /// #cost()} or {@link #bits()} are called.
    /// </summary>
    private class DocIdSetIteratorAcceptDocs : AcceptDocs
    {
        private readonly IOSupplier<DocIdSetIterator> iteratorSupplier;
        private readonly Bits liveDocs;
        private readonly int maxDoc;
        private Lucene.Util.BitSet acceptBitSet;
        private int cardinality;
        internal DocIdSetIteratorAcceptDocs(IOSupplier<DocIdSetIterator> iteratorSupplier, Bits liveDocs, int maxDoc)
        {
            this.iteratorSupplier = Objects.RequireNonNull(iteratorSupplier);
            this.liveDocs = liveDocs;
            this.maxDoc = maxDoc;
        }

        private void CreateBitSetAcceptDocsIfNecessary()
        {
            if (acceptBitSet == null)
            {
                // Pass the raw iterator: #createBitSet applies liveDocs itself, and filtering upfront
                // would hide DocIdSetIterator#intoBitSet behind a wrapper that has no bulk implementation.
                DocIdSetIterator iterator = Objects.RequireNonNull(iteratorSupplier());
                acceptBitSet = Objects.RequireNonNull(CreateBitSet(iterator, liveDocs, maxDoc));
                cardinality = acceptBitSet.Cardinality();
            }
        }

        public override Bits Bits()
        {
            CreateBitSetAcceptDocsIfNecessary();
            return acceptBitSet;
        }

        public override int Cost()
        {
            CreateBitSetAcceptDocsIfNecessary();
            return cardinality;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            if (acceptBitSet != null)
            {
                return new BitSetIterator(acceptBitSet, cardinality);
            }

            DocIdSetIterator iterator = Objects.RequireNonNull(iteratorSupplier());
            return AcceptDocs.GetFilteredDocIdSetIterator(iterator, liveDocs);
        }
    }

    private static DocIdSetIterator GetFilteredDocIdSetIterator(DocIdSetIterator iterator, Bits liveDocs)
    {
        if (liveDocs != null)
        {
            iterator = new AnonymousFilteredDocIdSetIterator(iterator, liveDocs);
        }

        return iterator;
    }

    private sealed class AnonymousFilteredDocIdSetIterator : FilteredDocIdSetIterator
    {
        protected override bool Match(int doc)
        {
            return liveDocs[doc];
        }

        private readonly Lucene.Search.DocIdSetIterator iterator;
        private readonly Bits liveDocs;
        public AnonymousFilteredDocIdSetIterator(Lucene.Search.DocIdSetIterator iterator, Bits liveDocs) : base(iterator)
        {
            this.iterator = iterator;
            this.liveDocs = liveDocs;
        }
    }
}
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Higher-level abstraction for document acceptance filtering. Can be consumed in either
/// random-access (Bits) or sequential (DocIdSetIterator) pattern.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class AcceptDocs
{
    /// <summary>
    /// Random access to the accepted documents.
    /// </summary>
    /// <returns>Bits instance for random access, or null if all documents are accepted</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public abstract IBits GetBits();
    /// <summary>
    /// <para>
    /// Create a new iterator of accepted docs. There accepted docs already ignore deleted docs.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: If you also plan on calling <see cref="GetBits()"/> or <see cref="Cost"/>, it is
    /// recommended to call these methods before <see cref="GetIterator()"/> for better performance.
    /// </para>
    /// </summary>
    /// <returns>DocIdSetIterator for sequential access</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public abstract DocIdSetIterator GetIterator();
    /// <summary>
    /// <para>
    /// Return an approximation of the number of accepted documents. This is typically useful to decide
    /// whether to consume these accept docs using random access (<see cref="GetBits()"/>) or sequential access
    /// (<see cref="GetIterator()"/>).
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This must not be called after <see cref="GetIterator()"/>.
    /// </para>
    /// </summary>
    /// <returns>approximate cost</returns>
    public abstract int Cost { get; }
    /// <summary>
    /// Create AcceptDocs from a <see cref="Lucene.Util.IBits"/> instance representing live documents. A <c>null</c>
    /// instance is interpreted as matching all documents, like in <see cref="Lucene.Index.LeafReader.LiveDocs"/>.
    /// </summary>
    /// <param name="bits">the Bits instance for random access</param>
    /// <param name="maxDoc">the number of documents in the reader</param>
    /// <returns>AcceptDocs wrapping the Bits</returns>
    public static AcceptDocs FromLiveDocs(IBits bits, int maxDoc)
    {
        return new BitsAcceptDocs(bits, maxDoc);
    }

    /// <summary>
    /// Create AcceptDocs from an <see cref="IOSupplier{T}"/> of <see cref="DocIdSetIterator"/>, optionally filtered
    /// by live documents.
    /// </summary>
    /// <param name="iteratorSupplier">a DocIdSetIterator iterator</param>
    /// <param name="liveDocs">Bits representing live documents, or <c>null</c> if no deleted docs.</param>
    /// <param name="maxDoc">the number of documents in the reader</param>
    /// <returns>AcceptDocs wrapping the iterator</returns>
    public static AcceptDocs FromIteratorSupplier(IOSupplier<DocIdSetIterator> iteratorSupplier, IBits liveDocs, int maxDoc)
    {
        return new DocIdSetIteratorAcceptDocs(iteratorSupplier, liveDocs, maxDoc);
    }

    private static BitSet CreateBitSet(DocIdSetIterator iterator, IBits liveDocs, int maxDoc)
    {
        if (liveDocs == null && iterator is BitSetIterator bitSetIterator)
        {
            // If we already have a BitSet and no deletions, reuse the BitSet
            return bitSetIterator.BitSet;
        }
        else
        {
            // same as BitSet#of
            int threshold = maxDoc >> 7;
            if (iterator.Cost >= threshold)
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
                return BitSet.Of(AcceptDocs.GetFilteredDocIdSetIterator(iterator, liveDocs), maxDoc); // create a sparse bitset
            }
        }
    }

    /// <summary>
    /// Impl backed by Bits, expected to be somewhat dense, except when a <see cref="BitSet"/> is provided,
    /// in which case it's not necessarily dense.
    /// </summary>
    private class BitsAcceptDocs : AcceptDocs
    {
        private readonly IBits bits;
        private readonly int maxDoc;
        internal BitsAcceptDocs(IBits bits, int maxDoc)
        {
            if (bits != null && bits.Length != maxDoc)
            {
                throw new ArgumentException("Bits length = " + bits.Length + " != maxDoc = " + maxDoc);
            }

            this.bits = bits;
            if (bits is BitSet bitSet)
            {
                this.maxDoc = Objects.RequireNonNull(bitSet).Cardinality();
            }
            else
            {
                this.maxDoc = maxDoc;
            }
        }

        public override IBits GetBits()
        {
            return bits;
        }

        public override DocIdSetIterator GetIterator()
        {
            if (bits is BitSet bitSet)
            {
                return new BitSetIterator(bitSet, maxDoc);
            }

            return AcceptDocs.GetFilteredDocIdSetIterator(DocIdSetIterator.All(maxDoc), bits);
        }

        public override int Cost
        {
            get
            {
                // We have no better estimate. This should be ok in practice since background merges should
                // keep the number of deletes under control (< 20% by default).
                return maxDoc;
            }
        }
    }

    /// <summary>
    /// Impl backed by a <see cref="DocIdSetIterator"/>, which lazily creates a <see cref="BitSet"/> if <see cref="Cost"/> or <see cref="GetBits()"/> are called.
    /// </summary>
    private class DocIdSetIteratorAcceptDocs : AcceptDocs
    {
        private readonly IOSupplier<DocIdSetIterator> iteratorSupplier;
        private readonly IBits liveDocs;
        private readonly int maxDoc;
        private BitSet acceptBitSet;
        private int cardinality;
        internal DocIdSetIteratorAcceptDocs(IOSupplier<DocIdSetIterator> iteratorSupplier, IBits liveDocs, int maxDoc)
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

        public override IBits GetBits()
        {
            CreateBitSetAcceptDocsIfNecessary();
            return acceptBitSet;
        }

        public override int Cost
        {
            get
            {
                CreateBitSetAcceptDocsIfNecessary();
                return cardinality;
            }
        }

        public override DocIdSetIterator GetIterator()
        {
            if (acceptBitSet != null)
            {
                return new BitSetIterator(acceptBitSet, cardinality);
            }

            DocIdSetIterator iterator = Objects.RequireNonNull(iteratorSupplier());
            return AcceptDocs.GetFilteredDocIdSetIterator(iterator, liveDocs);
        }
    }

    private static DocIdSetIterator GetFilteredDocIdSetIterator(DocIdSetIterator iterator, IBits liveDocs)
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

        private readonly IBits liveDocs;
        public AnonymousFilteredDocIdSetIterator(DocIdSetIterator iterator, IBits liveDocs) : base(iterator)
        {
            this.liveDocs = liveDocs;
        }
    }
}

using Lucene.Search;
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

namespace Lucene.Util;
public sealed class DenseLiveDocs : LiveDocs
{
    private readonly FixedBitSet liveDocs;
    private readonly int maxDoc;
    // Cached at construction for performance. Safe because this class is immutable.
    // Eliminates repeated cardinality() and subtraction operations.
    private readonly int deletedCount;
    /// <summary>
    /// Creates a builder for constructing DenseLiveDocs instances.
    /// </summary>
    /// <param name = "liveDocs">bit set where set bits represent LIVE documents</param>
    /// <param name = "maxDoc">the maximum document ID (exclusive)</param>
    /// <returns>a new builder instance</returns>
    public static BuilderClass Builder(FixedBitSet liveDocs, int maxDoc)
    {
        return new BuilderClass(liveDocs, maxDoc);
    }

    /// <summary>
    /// Builder for creating DenseLiveDocs instances with optional pre-computed deleted count.
    /// </summary>
    public sealed class BuilderClass
    {
        private readonly FixedBitSet liveDocs;
        private readonly int maxDoc;
        private int? deletedCount;
        public BuilderClass(FixedBitSet liveDocs, int maxDoc)
        {
            this.liveDocs = liveDocs;
            this.maxDoc = maxDoc;
        }

        /// <summary>
        /// Sets the pre-computed deleted document count, avoiding cardinality computation.
        /// </summary>
        /// <param name = "deletedCount">the number of deleted documents</param>
        /// <returns>this builder</returns>
        public BuilderClass WithDeletedCount(int deletedCount)
        {
            this.deletedCount = deletedCount;
            return this;
        }

        /// <summary>
        /// Builds the DenseLiveDocs instance.
        /// </summary>
        /// <returns>a new DenseLiveDocs instance</returns>
        /// <exception cref = "IllegalArgumentException">if deletedCount is outside valid range [0, maxDoc]</exception>
        public DenseLiveDocs Build()
        {
            int count = deletedCount ?? (maxDoc - liveDocs.Cardinality());
            if (count < 0 || count > maxDoc)
            {
                throw new ArgumentException("deletedCount=" + count + " is outside valid range [0, " + maxDoc + "]");
            }

            if (Asserts.Enabled && !(count == (maxDoc - liveDocs.Cardinality())))
                throw new InvalidOperationException("deletedCount=" + count + " does not match maxDoc - liveDocs.cardinality()=" + (maxDoc - liveDocs.Cardinality()));
            return new DenseLiveDocs(liveDocs, maxDoc, count);
        }
    }

    private DenseLiveDocs(FixedBitSet liveDocs, int maxDoc, int deletedCount)
    {
        if (Asserts.Enabled && !(liveDocs.Length() >= maxDoc))
            throw new InvalidOperationException("liveDocs.Length()>=maxDoc");
        this.maxDoc = maxDoc;
        this.liveDocs = liveDocs;
        this.deletedCount = deletedCount;
    }

    public bool Get(int index)
    {
        return liveDocs[index];
    }

    public int Length()
    {
        return maxDoc;
    }

    /// <summary>
    /// {@inheritDoc}
    ///
    /// <p>Live documents are stored in a {@link FixedBitSet}, so the mask is applied with a word-wise
    /// AND through {@link FixedBitSet#andRange}, which auto-vectorizes. Writing {@code w} for the
    /// number of bits of {@code bitSet} that this instance covers, this reads and writes {@code w/64}
    /// words whatever {@code bitSet} contains. The default implementation walks {@code bitSet} with
    /// {@link FixedBitSet#nextSetBit}, which reads the same {@code w/64} words one at a time, and
    /// additionally calls {@link #get} once per set bit. One vectorized word AND is roughly an order
    /// of magnitude cheaper than one {@code get}, so this implementation is the cheaper of the two
    /// from a handful of set bits per window upwards, and the gap grows linearly with the number of
    /// set bits from there. Callers therefore do not need to measure the density of {@code bitSet}
    /// first, and most do not: below the crossover the two are within a few tens of nanoseconds per
    /// window, and for a {@code w} of a few thousand bits {@link FixedBitSet#cardinality} costs about
    /// as much as the mask itself.
    ///
    /// <p>Same structure as {@link FixedBitSet#applyMask}, bounded on {@code maxDoc} rather than
    /// {@code liveDocs.length()} when the backing bit set is padded.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">unless every set bit of {@code bitSet} at index {@code i}
    /// satisfies {@code offset + i < maxDoc}</exception>
    public void ApplyMask(FixedBitSet bitSet, int offset)
    {
        // Note: Some scorers don't track maxDoc and may thus call this method with an offset that is
        // beyond maxDoc.
        // The mask is bounded on maxDoc rather than on liveDocs.length(): the backing bit set is only
        // required to be at least maxDoc long, and bits beyond maxDoc are not part of this Bits.
        int length = Math.Min(bitSet.Length(), maxDoc - offset);
        if (length >= 0)
        {
            FixedBitSet.AndRange(liveDocs, offset, bitSet, 0, length);
        }

        if (length < bitSet.Length() && bitSet.NextSetBit(Math.Max(0, length)) != DocIdSetIterator.NO_MORE_DOCS)
        {
            throw new ArgumentException("Some bits are set beyond the end of live docs");
        }
    }

    public DocIdSetIterator LiveDocsIterator()
    {
        return new BitSetIterator(liveDocs, maxDoc - deletedCount);
    }

    public DocIdSetIterator DeletedDocsIterator()
    {
        return new FilteredDocIdSetIterator(maxDoc, deletedCount, ((doc) => !liveDocs[doc]));
    }

    public int DeletedCount()
    {
        return deletedCount;
    }

    /// <summary>
    /// Returns the memory usage in bytes.
    /// </summary>
    /// <returns>estimated memory usage in bytes</returns>
    public long RamBytesUsed()
    {
        return liveDocs.RamBytesUsed();
    }

    public override string ToString()
    {
        return "DenseLiveDocs(maxDoc=" + maxDoc + ", deleted=" + DeletedCount() + ", deletionRate=" + String.Format(Locale.ROOT, "{0:F2}%", 100.0 * DeletedCount() / maxDoc) + ")";
    }

    public bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
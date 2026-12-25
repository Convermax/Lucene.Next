using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="ILiveDocs"/> implementation optimized for dense deletions.
/// </para>
/// <para>
/// This implementation stores LIVE documents using <see cref="FixedBitSet"/>, which is the traditional
/// approach used by Lucene. This provides:
/// </para>
/// <list type="bullet">
/// <item><description>O(1) random access via <c>Get(int)</c></description></item>
/// <item><description>Memory usage proportional to maxDoc</description></item>
/// <item><description>Efficient iteration over live documents</description></item>
/// </list>
/// <para>
/// This is most efficient when deletions are dense. For sparser deletions, <see cref="SparseLiveDocs"/>
/// should be used instead.
/// </para>
/// <para>
/// <b>Standard semantics:</b> Set bits represent LIVE documents, which is the traditional Lucene
/// approach:
/// </para>
/// <list type="bullet">
/// <item><description><c>Get(int)</c> returns <c>true</c> if doc is LIVE (bit IS set in liveDocs)</description></item>
/// <item><description><c>DeletedDocsIterator()</c> iterates documents where bit is NOT set in liveDocs</description></item>
/// </list>
/// <para>
/// <b>Immutability:</b> This class is immutable once constructed. Instances are typically created
/// using the <c>Builder</c> via <c>Builder(FixedBitSet, int)</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class DenseLiveDocs : ILiveDocs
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
        /// <exception cref="ArgumentException">if deletedCount is outside valid range [0, maxDoc]</exception>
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
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// Live documents are stored in a <see cref="FixedBitSet"/>, so the mask is applied with a word-wise
    /// AND through <see cref="FixedBitSet.AndRange"/>, which auto-vectorizes. Writing <c>w</c> for the
    /// number of bits of <c>bitSet</c> that this instance covers, this reads and writes <c>w/64</c>
    /// words whatever <c>bitSet</c> contains. The default implementation walks <c>bitSet</c> with
    /// <see cref="FixedBitSet.NextSetBit(int)"/>, which reads the same <c>w/64</c> words one at a time, and
    /// additionally calls <see cref="Get"/> once per set bit. One vectorized word AND is roughly an order
    /// of magnitude cheaper than one <c>get</c>, so this implementation is the cheaper of the two
    /// from a handful of set bits per window upwards, and the gap grows linearly with the number of
    /// set bits from there. Callers therefore do not need to measure the density of <c>bitSet</c>
    /// first, and most do not: below the crossover the two are within a few tens of nanoseconds per
    /// window, and for a <c>w</c> of a few thousand bits <see cref="FixedBitSet.Cardinality()"/> costs about
    /// as much as the mask itself.
    /// </para>
    /// <para>
    /// Same structure as <see cref="FixedBitSet.ApplyMask"/>, bounded on <c>maxDoc</c> rather than
    /// <c>liveDocs.length()</c> when the backing bit set is padded.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">unless every set bit of <c>bitSet</c> at index <c>i</c>
    /// satisfies <c>offset + i &lt; maxDoc</c></exception>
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
        return new FilteredDocIdSetIterator(maxDoc, deletedCount, (doc) => !liveDocs[doc]);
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

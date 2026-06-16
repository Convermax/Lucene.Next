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
    public static Lucene.Search.BooleanQuery.Builder Builder(FixedBitSet liveDocs, int maxDoc)
    {
        return new Lucene.Search.BooleanQuery.Builder(liveDocs, maxDoc);
    }

    /// <summary>
    /// Builder for creating DenseLiveDocs instances with optional pre-computed deleted count.
    /// </summary>
    public sealed class Builder
    {
        private readonly FixedBitSet liveDocs;
        private readonly int maxDoc;
        private int deletedCount;
        private Builder(FixedBitSet liveDocs, int maxDoc)
        {
            this.liveDocs = liveDocs;
            this.maxDoc = maxDoc;
        }

        /// <summary>
        /// Sets the pre-computed deleted document count, avoiding cardinality computation.
        /// </summary>
        /// <param name = "deletedCount">the number of deleted documents</param>
        /// <returns>this builder</returns>
        public Lucene.Search.BooleanQuery.Builder WithDeletedCount(int deletedCount)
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
            int count = deletedCount != null ? deletedCount : (maxDoc - liveDocs.Cardinality());
            if (count < 0 || count > maxDoc)
            {
                throw new ArgumentException("deletedCount=" + count + " is outside valid range [0, " + maxDoc + "]");
            }

            if (!(count == (maxDoc - liveDocs.Cardinality())))
                Debug.Fail("deletedCount=" + count + " does not match maxDoc - liveDocs.cardinality()=" + (maxDoc - liveDocs.Cardinality()));
            return new DenseLiveDocs(liveDocs, maxDoc, count);
        }
    }

    private DenseLiveDocs(FixedBitSet liveDocs, int maxDoc, int deletedCount)
    {
        if (!(liveDocs.Length() >= maxDoc))
            Debug.Fail("liveDocs.Length()>=maxDoc");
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
        return "DenseLiveDocs(maxDoc=" + maxDoc + ", deleted=" + DeletedCount() + ", deletionRate=" + String.Format(Locale.ROOT, "%.2f%%", 100.0 * DeletedCount() / maxDoc) + ")";
    }

    public bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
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
public sealed class SparseLiveDocs : LiveDocs
{
    private readonly SparseFixedBitSet deletedDocs;
    private readonly int maxDoc;
    // Cached at construction for performance. Safe because this class is immutable.
    // Eliminates repeated O(n) cardinality() calls.
    private readonly int deletedCount;
    /// <summary>
    /// Creates a builder for constructing SparseLiveDocs instances.
    /// </summary>
    /// <param name = "deletedDocs">bit set where set bits represent DELETED documents</param>
    /// <param name = "maxDoc">the maximum document ID (exclusive)</param>
    /// <returns>a new builder instance</returns>
    public static Lucene.Search.BooleanQuery.Builder Builder(SparseFixedBitSet deletedDocs, int maxDoc)
    {
        return new Lucene.Search.BooleanQuery.Builder(deletedDocs, maxDoc);
    }

    /// <summary>
    /// Builder for creating SparseLiveDocs instances with optional pre-computed deleted count.
    /// </summary>
    public sealed class Builder
    {
        private readonly SparseFixedBitSet deletedDocs;
        private readonly int maxDoc;
        private int deletedCount;
        private Builder(SparseFixedBitSet deletedDocs, int maxDoc)
        {
            this.deletedDocs = deletedDocs;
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
        /// Builds the SparseLiveDocs instance.
        /// </summary>
        /// <returns>a new SparseLiveDocs instance</returns>
        /// <exception cref = "IllegalArgumentException">if deletedCount is outside valid range [0, maxDoc]</exception>
        public SparseLiveDocs Build()
        {
            int count = deletedCount != null ? deletedCount : deletedDocs.Cardinality();
            if (count < 0 || count > maxDoc)
            {
                throw new ArgumentException("deletedCount=" + count + " is outside valid range [0, " + maxDoc + "]");
            }

            if (!(count == deletedDocs.Cardinality()))
                Debug.Fail("deletedCount=" + count + " does not match deletedDocs.cardinality()=" + deletedDocs.Cardinality());
            return new SparseLiveDocs(deletedDocs, maxDoc, count);
        }
    }

    private SparseLiveDocs(SparseFixedBitSet deletedDocs, int maxDoc, int deletedCount)
    {
        if (!(deletedDocs.length >= maxDoc))
            Debug.Fail("deletedDocs.length>=maxDoc");
        this.maxDoc = maxDoc;
        this.deletedDocs = deletedDocs;
        this.deletedCount = deletedCount;
    }

    public bool Get(int index)
    {
        return !deletedDocs[index];
    }

    public int Length()
    {
        return maxDoc;
    }

    public DocIdSetIterator LiveDocsIterator()
    {
        return new FilteredDocIdSetIterator(maxDoc, maxDoc - deletedCount, ((doc) => !deletedDocs[doc]));
    }

    public DocIdSetIterator DeletedDocsIterator()
    {
        return new BitSetIterator(deletedDocs, deletedCount);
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
        return deletedDocs.RamBytesUsed();
    }

    public override string ToString()
    {
        return "SparseLiveDocs(maxDoc=" + maxDoc + ", deleted=" + DeletedCount() + ", deletionRate=" + String.Format(Locale.ROOT, "%.2f%%", 100.0 * DeletedCount() / maxDoc) + ")";
    }

    public bool this[int index]
    {
        get
        {
            return Get(index);
        }
    }
}
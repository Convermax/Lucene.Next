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

namespace Lucene.Search.Knn;
public abstract class KnnSearchStrategy
{
    public static readonly int DEFAULT_FILTERED_SEARCH_THRESHOLD = 60;
    /// <summary>
    /// Override and implement search strategy instance equivalence properly in a subclass.
    /// </summary>
    public abstract override bool Equals(object obj);
    /// <summary>
    /// Override and implement search strategy hash code properly in a subclass.
    /// </summary>
    /// <remarks>@see#equals(Object)</remarks>
    public abstract override int GetHashCode();
    /// <summary>
    /// Signal processing of the next block of vectors.
    /// </summary>
    public abstract void NextVectorsBlock();
    /// <summary>
    /// A strategy for kNN search that uses HNSW
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Hnsw : KnnSearchStrategy
    {
        public static readonly Hnsw DEFAULT = new Hnsw(DEFAULT_FILTERED_SEARCH_THRESHOLD);
        internal readonly int filteredSearchThreshold;
        /// <summary>
        /// Create a new Hnsw strategy
        /// </summary>
        /// <param name = "filteredSearchThreshold">threshold for filtered search, a percentage value from 0 to
        ///     100 where 0 means never use filtered search and 100 means always use filtered search.</param>
        public Hnsw(int filteredSearchThreshold)
        {
            if (filteredSearchThreshold < 0 || filteredSearchThreshold > 100)
            {
                throw new ArgumentException("filteredSearchThreshold must be >= 0 and <= 100");
            }

            this.filteredSearchThreshold = filteredSearchThreshold;
        }

        public virtual int FilteredSearchThreshold()
        {
            return filteredSearchThreshold;
        }

        /// <summary>
        /// Whether to use filtered search based on the ratio of vectors that pass the filter
        /// </summary>
        /// <param name = "ratioPassingFilter">ratio of vectors that pass the filter</param>
        /// <returns>true if filtered search should be used</returns>
        public bool UseFilteredSearch(float ratioPassingFilter)
        {
            if (Asserts.Enabled && !(ratioPassingFilter >= 0 && ratioPassingFilter <= 1))
                throw new InvalidOperationException("ratioPassingFilter>=0&&ratioPassingFilter<=1");
            return ratioPassingFilter * 100 < filteredSearchThreshold;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            Hnsw hnsw = (Hnsw)(o);
            return filteredSearchThreshold == hnsw.filteredSearchThreshold;
        }

        public override int GetHashCode()
        {
            return Objects.GetHashCode(filteredSearchThreshold);
        }

        public override void NextVectorsBlock()
        {
        }
    }

    /// <summary>
    /// A strategy for kNN search that uses a set of entry points to start the search
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Seeded : KnnSearchStrategy
    {
        private readonly DocIdSetIterator entryPoints;
        private readonly int numberOfEntryPoints;
        private readonly KnnSearchStrategy originalStrategy;
        public Seeded(DocIdSetIterator entryPoints, int numberOfEntryPoints, KnnSearchStrategy originalStrategy)
        {
            if (numberOfEntryPoints < 0)
            {
                throw new ArgumentException("numberOfEntryPoints must be >= 0");
            }

            this.numberOfEntryPoints = numberOfEntryPoints;
            if (numberOfEntryPoints > 0 && entryPoints == null)
            {
                throw new ArgumentException("entryPoints must not be null");
            }

            this.entryPoints = entryPoints == null ? DocIdSetIterator.Empty() : entryPoints;
            this.originalStrategy = originalStrategy;
        }

        /// <summary>
        /// Iterator of valid entry points for the kNN search
        /// </summary>
        /// <returns>DocIdSetIterator of entry points</returns>
        public virtual DocIdSetIterator EntryPoints()
        {
            return entryPoints;
        }

        /// <summary>
        /// Number of valid entry points for the kNN search
        /// </summary>
        /// <returns>number of entry points</returns>
        public virtual int NumberOfEntryPoints()
        {
            return numberOfEntryPoints;
        }

        /// <summary>
        /// Original strategy to use after seeding
        /// </summary>
        /// <returns>original strategy</returns>
        public virtual KnnSearchStrategy OriginalStrategy()
        {
            return originalStrategy;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            Seeded seeded = (Seeded)(o);
            return numberOfEntryPoints == seeded.numberOfEntryPoints && Objects.Equals(entryPoints, seeded.entryPoints) && Objects.Equals(originalStrategy, seeded.originalStrategy);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(entryPoints, numberOfEntryPoints, originalStrategy);
        }

        public override void NextVectorsBlock()
        {
            originalStrategy.NextVectorsBlock();
        }
    }

    /// <summary>
    /// A strategy for kNN search on HNSW that early exits when nearest neighbor collection rate
    /// saturates.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Patience : Hnsw
    {
        private readonly HnswQueueSaturationCollector collector;
        public Patience(HnswQueueSaturationCollector collector, int filteredSearchThreshold) : base(filteredSearchThreshold)
        {
            this.collector = collector;
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj) && Objects.Equals(collector, ((Patience)(obj)).collector);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(base.filteredSearchThreshold, collector);
        }

        public override void NextVectorsBlock()
        {
            collector.NextCandidate();
        }
    }
}
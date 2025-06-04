using Lucene.Search.Knn;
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
public interface KnnCollector
{
    /// <summary>
    /// If search visits too many documents, the results collector will terminate early. Usually, this
    /// is due to some restricted filter on the document set.
    /// 
    /// <p>When collection is earlyTerminated, the results are not a correct representation of k
    /// nearest neighbors.
    /// </summary>
    /// <returns>is the current result set marked as incomplete?</returns>
    bool EarlyTerminated();
    /// <summary>
    /// </summary>
    /// <param name = "count">increments the visited vector count, must be greater than 0.</param>
    void IncVisitedCount(int count);
    /// <summary>
    /// </summary>
    /// <returns>the current visited vector count</returns>
    long VisitedCount();
    /// <summary>
    /// </summary>
    /// <returns>the visited vector limit</returns>
    long VisitLimit();
    /// <summary>
    /// </summary>
    /// <returns>the expected number of collected results</returns>
    int K();
    /// <summary>
    /// Collect the provided docId and include in the result set.
    /// </summary>
    /// <param name = "docId">of the vector to collect</param>
    /// <param name = "similarity">its calculated similarity</param>
    /// <returns>true if the vector is collected</returns>
    bool Collect(int docId, float similarity);
    /// <summary>
    /// This method is utilized during search to ensure only competitive results are explored.
    /// 
    /// <p>Consequently, if this results collector wants to collect `k` results, this should return
    /// {@link Float#NEGATIVE_INFINITY} when not full.
    /// 
    /// <p>When full, the minimum score should be returned.
    /// </summary>
    /// <returns>the current minimum competitive similarity in the collection</returns>
    float MinCompetitiveSimilarity();
    /// <summary>
    /// This drains the collected nearest kNN results and returns them in a new {@link TopDocs}
    /// collection, ordered by score descending. NOTE: This is generally a destructive action and the
    /// collector should not be used after topDocs() is called.
    /// </summary>
    /// <returns>The collected top documents</returns>
    TopDocs TopDocs();
    /// <summary>
    /// </summary>
    /// <returns>the search strategy used by this collector, can be null</returns>
    KnnSearchStrategy GetSearchStrategy();
    /// <summary>
    /// KnnCollector.Decorator is the base class for decorators of KnnCollector objects, which extend
    /// the object with new behaviors.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    internal abstract class Decorator : KnnCollector
    {
        protected readonly KnnCollector collector;
        public Decorator(KnnCollector collector)
        {
            this.collector = collector;
        }

        public virtual bool EarlyTerminated()
        {
            return collector.EarlyTerminated();
        }

        public virtual void IncVisitedCount(int count)
        {
            collector.IncVisitedCount(count);
        }

        public virtual long VisitedCount()
        {
            return collector.VisitedCount();
        }

        public virtual long VisitLimit()
        {
            return collector.VisitLimit();
        }

        public virtual int K()
        {
            return collector.K();
        }

        public virtual bool Collect(int docId, float similarity)
        {
            return collector.Collect(docId, similarity);
        }

        public virtual float MinCompetitiveSimilarity()
        {
            return collector.MinCompetitiveSimilarity();
        }

        public virtual TopDocs TopDocs()
        {
            return collector.TopDocs();
        }

        public virtual KnnSearchStrategy GetSearchStrategy()
        {
            return collector.GetSearchStrategy();
        }
    }
}
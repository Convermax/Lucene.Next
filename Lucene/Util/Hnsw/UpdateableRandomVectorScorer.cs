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
using Lucene.Search;

namespace Lucene.Util.Hnsw;
public interface UpdateableRandomVectorScorer : RandomVectorScorer
{
    /// <summary>
    /// Changes the scoring ordinal to the given node. If the same scorer object is being used
    /// continually, this can be used to avoid creating a new scorer for each node.
    /// </summary>
    /// <param name = "node">the node to score against</param>
    /// <exception cref = "IOException">if an exception occurs initializing the scorer for the given node</exception>
    void SetScoringOrdinal(int node);
    /// <summary>
    /// Creates a default scorer for random access vectors.
    /// </summary>
    internal abstract class AbstractUpdateableRandomVectorScorer : UpdateableRandomVectorScorer, HasKnnVectorValues
    {
        private readonly KnnVectorValues values;
        /// <summary>
        /// Creates a new scorer for the given vector values.
        /// </summary>
        /// <param name = "values">the vector values</param>
        public AbstractUpdateableRandomVectorScorer(KnnVectorValues values)
        {
            this.values = values;
        }

        public virtual int MaxOrd()
        {
            return values.Size();
        }

        public virtual int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return values.GetAcceptOrds(acceptDocs);
        }

        public virtual KnnVectorValues Values()
        {
            return values;
        }

        public abstract void SetScoringOrdinal(int node);
        public abstract float Score(int node);
    }
}

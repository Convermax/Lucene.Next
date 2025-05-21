using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public interface RandomVectorScorer
{
    /// <summary>
    /// Returns the score between the query and the provided node.
    /// </summary>
    /// <param name = "node">a random node in the graph</param>
    /// <returns>the computed score</returns>
    float Score(int node);
    /// <summary>
    /// </summary>
    /// <returns>the maximum possible ordinal for this scorer</returns>
    int MaxOrd();
    /// <summary>
    /// Translates vector ordinal to the correct document ID. By default, this is an identity function.
    /// </summary>
    /// <param name = "ord">the vector ordinal</param>
    /// <returns>the document Id for that vector ordinal</returns>
    int OrdToDoc(int ord)
    {
        return ord;
    }

    /// <summary>
    /// Returns the {@link Bits} representing live documents. By default, this is an identity function.
    /// </summary>
    /// <param name = "acceptDocs">the accept docs</param>
    /// <returns>the accept docs</returns>
    Bits GetAcceptOrds(Bits acceptDocs)
    {
        return acceptDocs;
    }

    /// <summary>
    /// Creates a default scorer for random access vectors.
    /// </summary>
    internal abstract class AbstractRandomVectorScorer : RandomVectorScorer
    {
        private readonly KnnVectorValues values;
        /// <summary>
        /// Creates a new scorer for the given vector values.
        /// </summary>
        /// <param name = "values">the vector values</param>
        public AbstractRandomVectorScorer(KnnVectorValues values)
        {
            this.values = values;
        }

        public virtual int MaxOrd()
        {
            return values.Count();
        }

        public virtual int OrdToDoc(int ord)
        {
            return values.OrdToDoc(ord);
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return values.GetAcceptOrds(acceptDocs);
        }

        public abstract float Score(int node);
    }
}

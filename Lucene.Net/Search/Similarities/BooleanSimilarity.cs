using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public class BooleanSimilarity : Similarity
{
    private static readonly Similarity BM25_SIM = new BM25Similarity();
    /// <summary>
    /// Sole constructor
    /// </summary>
    public BooleanSimilarity()
    {
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        return BM25_SIM.ComputeNorm(state);
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        return new BooleanWeight(boost);
    }

    private class BooleanWeight : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
    {
        internal readonly float boost;
        internal BooleanWeight(float boost)
        {
            this.boost = boost;
        }

        public override float Score(float freq, long norm)
        {
            return boost;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            Explanation queryBoostExpl = Explanation.Match(boost, "boost, query boost");
            return Explanation.Match(queryBoostExpl.GetValue(), "score(" + GetType().GetSimpleName() + "), computed from:", queryBoostExpl);
        }
    }
}
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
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

namespace Org.Apache.Lucene.Tests.Search.Similarities;
public class AssertingSimilarity : Similarity
{
    private readonly Similarity @delegate;
    public AssertingSimilarity(Similarity @delegate)
    {
        this.@delegate = @delegate;
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        long norm = @delegate.ComputeNorm(state);
        return norm;
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        foreach (TermStatistics term in termStats)
        {
        }

        // TODO: check that TermStats is in bounds with respect to collection? e.g. docFreq <= maxDoc
        Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer = @delegate.Scorer(boost, collectionStats, termStats);
        return new AssertingSimScorer(scorer, boost);
    }

    internal class AssertingSimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
    {
        internal readonly Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer @delegate;
        internal readonly float boost;
        internal AssertingSimScorer(Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer @delegate, float boost) : base()
        {
            this.@delegate = @delegate;
            this.boost = boost;
        }

        public override float Score(float freq, long norm)
        {
            // result in bounds
            float score = @delegate.Score(freq, norm);
            return score;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            // result in bounds
            Explanation explanation = @delegate.Explain(freq, norm);
            return explanation;
        }
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + ")";
    }
}
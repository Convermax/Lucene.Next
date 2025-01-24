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
        if (!(state != null))
            throw new InvalidOperationException();
        if (!(state.GetLength() > 0))
            throw new InvalidOperationException();
        if (!(state.GetPosition() >= 0))
            throw new InvalidOperationException();
        if (!(state.GetOffset() >= 0))
            throw new InvalidOperationException();
        // TODO: seems to be 0 for omitTFAP?
        if (!(state.GetMaxTermFrequency() >= 0))
            throw new InvalidOperationException();
        if (!(state.GetMaxTermFrequency() <= state.GetLength()))
            throw new InvalidOperationException();
        if (!(state.GetNumOverlap() >= 0))
            throw new InvalidOperationException();
        if (!(state.GetNumOverlap() < state.GetLength()))
            throw new InvalidOperationException();
        if (!(state.GetUniqueTermCount() > 0))
            throw new InvalidOperationException();
        if (!(state.GetUniqueTermCount() <= state.GetLength()))
            throw new InvalidOperationException();
        long norm = @delegate.ComputeNorm(state);
        if (!(norm != 0))
            throw new InvalidOperationException();
        return norm;
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        if (!(boost >= 0))
            throw new InvalidOperationException();
        if (!(collectionStats != null))
            throw new InvalidOperationException();
        if (!(termStats.Length > 0))
            throw new InvalidOperationException();
        foreach (TermStatistics term in termStats)
        {
            if (!(term != null))
                throw new InvalidOperationException();
        }

        // TODO: check that TermStats is in bounds with respect to collection? e.g. docFreq <= maxDoc
        Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer = @delegate.Scorer(boost, collectionStats, termStats);
        if (!(scorer != null))
            throw new InvalidOperationException();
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
            // freq in bounds
            if (!(Float.IsFinite(freq)))
                throw new InvalidOperationException();
            if (!(freq > 0))
                throw new InvalidOperationException();
            // result in bounds
            float score = @delegate.Score(freq, norm);
            if (!(Float.IsFinite(score)))
                throw new InvalidOperationException();
            if (!(score <= @delegate.Score(freq, 1)))
                throw new InvalidOperationException();
            if (!(score >= 0))
                throw new InvalidOperationException();
            return score;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            // freq in bounds
            if (!(freq != null))
                throw new InvalidOperationException();
            if (!(Float.IsFinite(freq.GetValue().FloatValue())))
                throw new InvalidOperationException();
            // result in bounds
            Explanation explanation = @delegate.Explain(freq, norm);
            if (!(explanation != null))
                throw new InvalidOperationException();
            if (!(Float.IsFinite(explanation.GetValue().FloatValue())))
                throw new InvalidOperationException();
            // result matches score exactly
            if (!(explanation.GetValue().FloatValue() == @delegate.Score(freq.GetValue().FloatValue(), norm)))
                throw new InvalidOperationException();
            return explanation;
        }
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + ")";
    }
}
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
using System.Diagnostics;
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
            Debug.Fail("state!=null");
        if (!(state.GetLength() > 0))
            Debug.Fail("state.GetLength()>0");
        if (!(state.GetPosition() >= 0))
            Debug.Fail("state.GetPosition()>=0");
        if (!(state.GetOffset() >= 0))
            Debug.Fail("state.GetOffset()>=0");
        // TODO: seems to be 0 for omitTFAP?
        if (!(state.GetMaxTermFrequency() >= 0))
            Debug.Fail("state.GetMaxTermFrequency()>=0");
        if (!(state.GetMaxTermFrequency() <= state.GetLength()))
            Debug.Fail("state.GetMaxTermFrequency()<=state.GetLength()");
        if (!(state.GetNumOverlap() >= 0))
            Debug.Fail("state.GetNumOverlap()>=0");
        if (!(state.GetNumOverlap() < state.GetLength()))
            Debug.Fail("state.GetNumOverlap()<state.GetLength()");
        if (!(state.GetUniqueTermCount() > 0))
            Debug.Fail("state.GetUniqueTermCount()>0");
        if (!(state.GetUniqueTermCount() <= state.GetLength()))
            Debug.Fail("state.GetUniqueTermCount()<=state.GetLength()");
        long norm = @delegate.ComputeNorm(state);
        if (!(norm != 0))
            Debug.Fail("norm!=0");
        return norm;
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        if (!(boost >= 0))
            Debug.Fail("boost>=0");
        if (!(collectionStats != null))
            Debug.Fail("collectionStats!=null");
        if (!(termStats.Length > 0))
            Debug.Fail("termStats.length>0");
        foreach (TermStatistics term in termStats)
        {
            if (!(term != null))
                Debug.Fail("term!=null");
        }

        // TODO: check that TermStats is in bounds with respect to collection? e.g. docFreq <= maxDoc
        Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer = @delegate.Scorer(boost, collectionStats, termStats);
        if (!(scorer != null))
            Debug.Fail("scorer!=null");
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
                Debug.Fail("Float.IsFinite(freq)");
            if (!(freq > 0))
                Debug.Fail("freq>0");
            // result in bounds
            float score = @delegate.Score(freq, norm);
            if (!(Float.IsFinite(score)))
                Debug.Fail("Float.IsFinite(score)");
            if (!(score <= @delegate.Score(freq, 1)))
                Debug.Fail("score<=@delegate.Score(freq,1)");
            if (!(score >= 0))
                Debug.Fail("score>=0");
            return score;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            // freq in bounds
            if (!(freq != null))
                Debug.Fail("freq!=null");
            if (!(Float.IsFinite(freq.GetValue().FloatValue())))
                Debug.Fail("Float.IsFinite(freq.GetValue().FloatValue())");
            // result in bounds
            Explanation explanation = @delegate.Explain(freq, norm);
            if (!(explanation != null))
                Debug.Fail("explanation!=null");
            if (!(Float.IsFinite(explanation.GetValue().FloatValue())))
                Debug.Fail("Float.IsFinite(explanation.GetValue().FloatValue())");
            // result matches score exactly
            if (!(explanation.GetValue().FloatValue() == @delegate.Score(freq.GetValue().FloatValue(), norm)))
                Debug.Fail("explanation.GetValue().FloatValue()==@delegate.Score(freq.GetValue().FloatValue(),norm)");
            return explanation;
        }
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + ")";
    }
}
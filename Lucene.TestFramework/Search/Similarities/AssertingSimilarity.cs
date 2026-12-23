using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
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

namespace Lucene.Tests.Search.Similarities;
public class AssertingSimilarity : Similarity
{
    private readonly Similarity @delegate;
    public AssertingSimilarity(Similarity @delegate)
    {
        this.@delegate = @delegate;
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        if (Asserts.Enabled && !(state != null))
            throw new InvalidOperationException("state!=null");
        if (Asserts.Enabled && !(state.GetLength() > 0))
            throw new InvalidOperationException("state.GetLength()>0");
        if (Asserts.Enabled && !(state.GetPosition() >= 0))
            throw new InvalidOperationException("state.GetPosition()>=0");
        if (Asserts.Enabled && !(state.GetOffset() >= 0))
            throw new InvalidOperationException("state.GetOffset()>=0");
        // TODO: seems to be 0 for omitTFAP?
        if (Asserts.Enabled && !(state.GetMaxTermFrequency() >= 0))
            throw new InvalidOperationException("state.GetMaxTermFrequency()>=0");
        if (Asserts.Enabled && !(state.GetMaxTermFrequency() <= state.GetLength()))
            throw new InvalidOperationException("state.GetMaxTermFrequency()<=state.GetLength()");
        if (Asserts.Enabled && !(state.GetNumOverlap() >= 0))
            throw new InvalidOperationException("state.GetNumOverlap()>=0");
        if (Asserts.Enabled && !(state.GetNumOverlap() < state.GetLength()))
            throw new InvalidOperationException("state.GetNumOverlap()<state.GetLength()");
        if (Asserts.Enabled && !(state.GetUniqueTermCount() > 0))
            throw new InvalidOperationException("state.GetUniqueTermCount()>0");
        if (Asserts.Enabled && !(state.GetUniqueTermCount() <= state.GetLength()))
            throw new InvalidOperationException("state.GetUniqueTermCount()<=state.GetLength()");
        long norm = @delegate.ComputeNorm(state);
        if (Asserts.Enabled && !(norm != 0))
            throw new InvalidOperationException("norm!=0");
        return norm;
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        if (Asserts.Enabled && !(boost >= 0))
            throw new InvalidOperationException("boost>=0");
        if (Asserts.Enabled && !(fieldStats != null))
            throw new InvalidOperationException("fieldStats!=null");
        if (Asserts.Enabled && !(termStats.Length > 0))
            throw new InvalidOperationException("termStats.length>0");
        foreach (TermStats term in termStats)
        {
            if (Asserts.Enabled && !(term != null))
                throw new InvalidOperationException("term!=null");
        }

        // TODO: check that TermStats is in bounds with respect to collection? e.g. docFreq <= maxDoc
        Lucene.Search.Similarities.Similarity.SimScorer scorer = @delegate.Scorer(boost, fieldStats, termStats);
        if (Asserts.Enabled && !(scorer != null))
            throw new InvalidOperationException("scorer!=null");
        return new AssertingSimScorer(scorer, boost);
    }

    internal class AssertingSimScorer : Lucene.Search.Similarities.Similarity.SimScorer
    {
        internal readonly Lucene.Search.Similarities.Similarity.SimScorer @delegate;
        internal readonly float boost;
        internal AssertingSimScorer(Lucene.Search.Similarities.Similarity.SimScorer @delegate, float boost) : base()
        {
            this.@delegate = @delegate;
            this.boost = boost;
        }

        public override float Score(float freq, long norm)
        {
            // freq in bounds
            if (Asserts.Enabled && !(float.IsFinite(freq)))
                throw new InvalidOperationException("Float.IsFinite(freq)");
            if (Asserts.Enabled && !(freq > 0))
                throw new InvalidOperationException("freq>0");
            // result in bounds
            float score = @delegate.Score(freq, norm);
            if (Asserts.Enabled && !(float.IsFinite(score)))
                throw new InvalidOperationException("Float.IsFinite(score)");
            if (Asserts.Enabled && !(score <= @delegate.Score(freq, 1)))
                throw new InvalidOperationException("score<=@delegate.Score(freq,1)");
            if (Asserts.Enabled && !(score >= 0))
                throw new InvalidOperationException("score>=0");
            return score;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            // freq in bounds
            if (Asserts.Enabled && !(freq != null))
                throw new InvalidOperationException("freq!=null");
            if (Asserts.Enabled && !(float.IsFinite(freq.GetValue().FloatValue())))
                throw new InvalidOperationException("Float.IsFinite(freq.GetValue().FloatValue())");
            // result in bounds
            Explanation explanation = @delegate.Explain(freq, norm);
            if (Asserts.Enabled && !(explanation != null))
                throw new InvalidOperationException("explanation!=null");
            if (Asserts.Enabled && !(float.IsFinite(explanation.GetValue().FloatValue())))
                throw new InvalidOperationException("Float.IsFinite(explanation.GetValue().FloatValue())");
            // result matches score exactly
            if (Asserts.Enabled && !(explanation.GetValue().FloatValue() == @delegate.Score(freq.GetValue().FloatValue(), norm)))
                throw new InvalidOperationException("explanation.GetValue().FloatValue()==@delegate.Score(freq.GetValue().FloatValue(),norm)");
            return explanation;
        }

        public override BulkSimScorer AsBulkSimScorer()
        {
            BulkSimScorer bulkScorer = @delegate.AsBulkSimScorer();
            return new AnonymousBulkSimScorer(bulkScorer);
        }

        private sealed class AnonymousBulkSimScorer : BulkSimScorer
        {
            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                for (int i = 0; i < size; ++i)
                {
                    if (Asserts.Enabled && !(freqs[i] > 0))
                        throw new InvalidOperationException("freqs[i]>0");
                    if (Asserts.Enabled && !(norms[i] != 0))
                        throw new InvalidOperationException("norms[i]!=0");
                }

                bulkScorer.Score(size, freqs, norms, scores);
                for (int i = 0; i < size; ++i)
                {
                    float score = scores[i];
                    if (Asserts.Enabled && !(float.IsFinite(score)))
                        throw new InvalidOperationException("Float.IsFinite(score)");
                    if (Asserts.Enabled && !(score >= 0))
                        throw new InvalidOperationException("score>=0");
                }
            }

            private readonly BulkSimScorer bulkScorer;
            public AnonymousBulkSimScorer(BulkSimScorer bulkScorer)
            {
                this.bulkScorer = bulkScorer;
            }
        }
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + ")";
    }
}
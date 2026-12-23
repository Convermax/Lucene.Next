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

namespace Lucene.Queries.Intervals;
internal abstract class IntervalScoreFunction
{
    internal static IntervalScoreFunction SaturationFunction(float pivot)
    {
        if (pivot <= 0 || float.IsFinite(pivot) == false)
        {
            throw new ArgumentException("pivot must be > 0, got: " + pivot);
        }

        return new SaturationFunctionClass(pivot);
    }

    internal static IntervalScoreFunction SigmoidFunction(float pivot, float exp)
    {
        if (pivot <= 0 || float.IsFinite(pivot) == false)
        {
            throw new ArgumentException("pivot must be > 0, got: " + pivot);
        }

        if (exp <= 0 || float.IsFinite(exp) == false)
        {
            throw new ArgumentException("exp must be > 0, got: " + exp);
        }

        return new SigmoidFunctionClass(pivot, exp);
    }

    public abstract Similarity.SimScorer Scorer(float weight);
    public abstract Explanation Explain(string interval, float weight, float sloppyFreq);
    public abstract override bool Equals(object other);
    public abstract override int GetHashCode();
    public abstract override string ToString();
    private class SaturationFunctionClass : IntervalScoreFunction
    {
        internal readonly float pivot;
        public SaturationFunctionClass(float pivot)
        {
            this.pivot = pivot;
        }

        public override Similarity.SimScorer Scorer(float weight)
        {
            return new AnonymousLuceneSearchSimilaritiesSimilaritySimScorer(this, weight);
        }

        private sealed class AnonymousLuceneSearchSimilaritiesSimilaritySimScorer : Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                // should be f / (f + k) but we rewrite it to
                // 1 - k / (f + k) to make sure it doesn't decrease
                // with f in spite of rounding
                return weight * (1.0F - this.pclass.pivot / (this.pclass.pivot + freq));
            }

            private readonly SaturationFunctionClass pclass;
            private readonly float weight;
            public AnonymousLuceneSearchSimilaritiesSimilaritySimScorer(SaturationFunctionClass pclass, float weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }

        public override Explanation Explain(string interval, float weight, float sloppyFreq)
        {
            float score = Scorer(weight).Score(sloppyFreq, 1L);
            return Explanation.Match(score, "Saturation function on interval frequency, computed as w * S / (S + k) from:", Explanation.Match(weight, "w, weight of this function"), Explanation.Match(pivot, "k, pivot feature value that would give a score contribution equal to w/2"), Explanation.Match(sloppyFreq, "S, the sloppy frequency of the interval query " + interval));
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SaturationFunctionClass that = (SaturationFunctionClass)(o);
            return FloatUtils.Compare(that.pivot, pivot) == 0;
        }

        public override int GetHashCode()
        {
            return Objects.Hash(pivot);
        }

        public override string ToString()
        {
            return "SaturationFunction(pivot=" + JavaText.Format(pivot) + ")";
        }
    }

    private class SigmoidFunctionClass : IntervalScoreFunction
    {
        private readonly float pivot, a;
        private readonly double pivotPa;
        public SigmoidFunctionClass(float pivot, float a)
        {
            this.pivot = pivot;
            this.a = a;
            this.pivotPa = Math.Pow(pivot, a);
        }

        public override Similarity.SimScorer Scorer(float weight)
        {
            return new AnonymousLuceneSearchSimilaritiesSimilaritySimScorer1(this, weight);
        }

        private sealed class AnonymousLuceneSearchSimilaritiesSimilaritySimScorer1 : Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                // should be f^a / (f^a + k^a) but we rewrite it to
                // 1 - k^a / (f + k^a) to make sure it doesn't decrease
                // with f in spite of rounding
                return (float)((weight * (1.0F - this.pclass.pivotPa / (Math.Pow(freq, this.pclass.a) + this.pclass.pivotPa))));
            }

            private readonly SigmoidFunctionClass pclass;
            private readonly float weight;
            public AnonymousLuceneSearchSimilaritiesSimilaritySimScorer1(SigmoidFunctionClass pclass, float weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }

        public override Explanation Explain(string interval, float weight, float sloppyFreq)
        {
            float score = Scorer(weight).Score(sloppyFreq, 1L);
            return Explanation.Match(score, "Sigmoid function on interval frequency, computed as w * S^a / (S^a + k^a) from:", Explanation.Match(weight, "w, weight of this function"), Explanation.Match(pivot, "k, pivot feature value that would give a score contribution equal to w/2"), Explanation.Match(a, "a, exponent, higher values make the function grow slower before k and faster after k"), Explanation.Match(sloppyFreq, "S, the sloppy frequency of the interval query " + interval));
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SigmoidFunctionClass that = (SigmoidFunctionClass)(o);
            return FloatUtils.Compare(that.pivot, pivot) == 0 && FloatUtils.Compare(that.a, a) == 0;
        }

        public override int GetHashCode()
        {
            return Objects.Hash(pivot, a);
        }

        public override string ToString()
        {
            return "SigmoidFunction(pivot=" + JavaText.Format(pivot) + ", a=" + JavaText.Format(a) + ")";
        }
    }
}
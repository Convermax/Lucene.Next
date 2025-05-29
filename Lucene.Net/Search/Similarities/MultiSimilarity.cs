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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public class MultiSimilarity : Similarity
{
    /// <summary>
    /// the sub-similarities used to create the combined score
    /// </summary>
    protected readonly Similarity[] sims;
    /// <summary>
    /// Creates a MultiSimilarity which will sum the scores of the provided <code>sims</code>.
    /// </summary>
    public MultiSimilarity(Similarity[] sims)
    {
        this.sims = sims;
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        return sims[0].ComputeNorm(state);
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer[] subScorers = new Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer[sims.Length];
        for (int i = 0; i < subScorers.Length; i++)
        {
            subScorers[i] = sims[i].Scorer(boost, collectionStats, termStats);
        }

        return new MultiSimScorer(subScorers);
    }

    internal class MultiSimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
    {
        private readonly Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer[] subScorers;
        internal MultiSimScorer(Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer[] subScorers)
        {
            this.subScorers = subScorers;
        }

        public override float Score(float freq, long norm)
        {
            double sum = 0D;
            foreach (Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer subScorer in subScorers)
            {
                sum += subScorer.Score(freq, norm);
            }

            return (float)(sum);
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            IList<Explanation> subs = new List();
            foreach (Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer subScorer in subScorers)
            {
                subs.Add(subScorer.Explain(freq, norm));
            }

            return Explanation.Match(Score(freq.GetValue().FloatValue(), norm), "sum of:", subs);
        }
    }
}
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.Similarities.Similarity;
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

namespace Org.Apache.Lucene.Search;
public sealed class LeafSimScorer
{
    private readonly Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer;
    private readonly NumericDocValues norms;
    /// <summary>
    /// Sole constructor: Score documents of {@code reader} with {@code scorer}.
    /// </summary>
    public LeafSimScorer(Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer, LeafReader reader, string field, bool needsScores)
    {
        this.scorer = Objects.RequireNonNull(scorer);
        norms = needsScores ? reader.GetNormValues(field) : null;
    }

    /// <summary>
    /// Return the wrapped {@link SimScorer}.
    /// </summary>
    public Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer GetSimScorer()
    {
        return scorer;
    }

    private long GetNormValue(int doc)
    {
        if (norms != null)
        {
            bool found = norms.AdvanceExact(doc);
            if (!(found))
                Debug.Fail("found");
            return norms.LongValue();
        }
        else
        {
            // default norm
            return 1L;
        }
    }

    /// <summary>
    /// Score the provided document assuming the given term document frequency. This method must be
    /// called on non-decreasing sequences of doc ids.
    /// </summary>
    /// <remarks>@seeSimScorer#score(float, long)</remarks>
    public float Score(int doc, float freq)
    {
        return scorer.Score(freq, GetNormValue(doc));
    }

    /// <summary>
    /// Explain the score for the provided document assuming the given term document frequency. This
    /// method must be called on non-decreasing sequences of doc ids.
    /// </summary>
    /// <remarks>@seeSimScorer#explain(Explanation, long)</remarks>
    public Explanation Explain(int doc, Explanation freqExpl)
    {
        return scorer.Explain(freqExpl, GetNormValue(doc));
    }
}
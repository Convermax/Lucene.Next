using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.Similarities.Similarity;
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

namespace Lucene.Queries.Spans;
public class SpanScorer : Scorer
{
    protected readonly Spans spans;
    protected readonly Lucene.Search.Similarities.Similarity.SimScorer scorer;
    protected readonly NumericDocValues norms;
    /// <summary>
    /// accumulated sloppy freq (computed in setFreqCurrentDoc)
    /// </summary>
    private float freq;
    // last doc we called setFreqCurrentDoc() for
    private int lastScoredDoc = -1;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SpanScorer(Spans spans, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms)
    {
        this.spans = Objects.RequireNonNull(spans);
        this.scorer = scorer;
        this.norms = norms;
    }

    /// <summary>
    /// return the Spans for this Scorer *
    /// </summary>
    public virtual Spans GetSpans()
    {
        return spans;
    }

    public override int DocID()
    {
        return spans.DocID();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return spans;
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return spans.AsTwoPhaseIterator();
    }

    /// <summary>
    /// Score the current doc. The default implementation scores the doc with the similarity using the
    /// slop-adjusted {@link #freq}.
    /// </summary>
    public virtual float ScoreCurrentDoc()
    {
        if (Asserts.Enabled && !(scorer != null))
            throw new InvalidOperationException(GetType() + " has a null docScorer!");
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(DocID()))
        {
            norm = norms.LongValue();
        }

        return scorer.Score(freq, norm);
    }

    /// <summary>
    /// Sets {@link #freq} for the current document.
    /// 
    /// <p>This will be called at most once per document.
    /// </summary>
    protected void SetFreqCurrentDoc()
    {
        freq = 0.0F;
        spans.DoStartCurrentDoc();
        if (Asserts.Enabled && !(spans.StartPosition() == -1))
            throw new InvalidOperationException("incorrect initial start position, " + spans);
        if (Asserts.Enabled && !(spans.EndPosition() == -1))
            throw new InvalidOperationException("incorrect initial end position, " + spans);
        int prevStartPos = -1;
        int prevEndPos = -1;
        int startPos = spans.NextStartPosition();
        if (Asserts.Enabled && !(startPos != Spans.NO_MORE_POSITIONS))
            throw new InvalidOperationException("initial startPos NO_MORE_POSITIONS, " + spans);
        do
        {
            if (Asserts.Enabled && !(startPos >= prevStartPos))
                throw new InvalidOperationException("startPos>=prevStartPos");
            int endPos = spans.EndPosition();
            if (Asserts.Enabled && !(endPos != Spans.NO_MORE_POSITIONS))
                throw new InvalidOperationException("endPos!=Spans.NO_MORE_POSITIONS");
            // This assertion can fail for Or spans on the same term:
            // assert (startPos != prevStartPos) || (endPos > prevEndPos) : "non increased
            // endPos="+endPos;
            if (Asserts.Enabled && !((startPos != prevStartPos) || (endPos >= prevEndPos)))
                throw new InvalidOperationException("decreased endPos=" + endPos);
            if (scorer == null)
            {
                // scores not required, break out here
                freq = 1;
                return;
            }

            freq += (1.0f / (1.0f + spans.Width()));
            spans.DoCurrentSpans();
            prevStartPos = startPos;
            prevEndPos = endPos;
            startPos = spans.NextStartPosition();
        }
        while (startPos != Spans.NO_MORE_POSITIONS);
        if (Asserts.Enabled && !(spans.StartPosition() == Spans.NO_MORE_POSITIONS))
            throw new InvalidOperationException("incorrect final start position, " + spans);
        if (Asserts.Enabled && !(spans.EndPosition() == Spans.NO_MORE_POSITIONS))
            throw new InvalidOperationException("incorrect final end position, " + spans);
    }

    /// <summary>
    /// Ensure setFreqCurrentDoc is called, if not already called for the current doc.
    /// </summary>
    private void EnsureFreq()
    {
        int currentDoc = DocID();
        if (lastScoredDoc != currentDoc)
        {
            SetFreqCurrentDoc();
            lastScoredDoc = currentDoc;
        }
    }

    public override float Score()
    {
        EnsureFreq();
        return ScoreCurrentDoc();
    }

    public override float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    /// <summary>
    /// Returns the intermediate "sloppy freq" adjusted for edit distance
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    internal float SloppyFreq()
    {
        EnsureFreq();
        return freq;
    }
}
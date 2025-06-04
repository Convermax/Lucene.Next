using Lucene.Index;
using static Lucene.Search.Similarities.Similarity;
using Lucene.Util;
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

namespace Lucene.Search;
public sealed class TermScorer : Scorer
{
    private readonly PostingsEnum postingsEnum;
    private readonly DocIdSetIterator iterator;
    private readonly Lucene.Search.Similarities.Similarity.SimScorer scorer;
    private readonly BulkSimScorer bulkScorer;
    private readonly NumericDocValues norms;
    private readonly ImpactsDISI impactsDisi;
    private readonly MaxScoreCache maxScoreCache;
    private long[] normValues = LongsRef.EMPTY_LONGS;
    /// <summary>
    /// Construct a {@link TermScorer} that will iterate all documents.
    /// </summary>
    public TermScorer(PostingsEnum postingsEnum, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms)
    {
        iterator = this.postingsEnum = postingsEnum;
        ImpactsEnum impactsEnum = new SlowImpactsEnum(postingsEnum);
        maxScoreCache = new MaxScoreCache(impactsEnum, scorer);
        impactsDisi = null;
        this.scorer = scorer;
        this.norms = norms;
        this.bulkScorer = scorer.AsBulkSimScorer();
    }

    /// <summary>
    /// Construct a {@link TermScorer} that will use impacts to skip blocks of non-competitive
    /// documents.
    /// </summary>
    public TermScorer(ImpactsEnum impactsEnum, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms, bool topLevelScoringClause)
    {
        postingsEnum = impactsEnum;
        maxScoreCache = new MaxScoreCache(impactsEnum, scorer);
        if (topLevelScoringClause)
        {
            impactsDisi = new ImpactsDISI(impactsEnum, maxScoreCache);
            iterator = impactsDisi;
        }
        else
        {
            impactsDisi = null;
            iterator = impactsEnum;
        }

        this.scorer = scorer;
        this.norms = norms;
        this.bulkScorer = scorer.AsBulkSimScorer();
    }

    public override int DocID()
    {
        return postingsEnum.DocID();
    }

    /// <summary>
    /// Returns term frequency in the current document.
    /// </summary>
    public int Freq()
    {
        return postingsEnum.Freq();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return iterator;
    }

    public override float Score()
    {
        var postingsEnum = this.postingsEnum;
        var norms = this.norms;
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(postingsEnum.DocID()))
        {
            norm = norms.LongValue();
        }

        return scorer.Score(postingsEnum.Freq(), norm);
    }

    public override float SmoothingScore(int docId)
    {
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(docId))
        {
            norm = norms.LongValue();
        }

        return scorer.Score(0, norm);
    }

    public override int AdvanceShallow(int target)
    {
        return maxScoreCache.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        return maxScoreCache.GetMaxScore(upTo);
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        if (impactsDisi != null)
        {
            impactsDisi.SetMinCompetitiveScore(minScore);
        }
    }

    public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        for (;;)
        {
            if (impactsDisi != null)
            {
                impactsDisi.EnsureCompetitive();
            }

            postingsEnum.NextPostings(upTo, buffer);
            if (liveDocs != null && buffer.size != 0)
            {
                // An empty return value indicates that there are no more docs before upTo. We may be
                // unlucky, and there are docs left, but all docs from the current batch happen to be marked
                // as deleted. So we need to iterate until we find a batch that has at least one non-deleted
                // doc.
                buffer.Apply(liveDocs);
                if (buffer.size == 0)
                {
                    continue;
                }
            }

            break;
        }

        int size = buffer.size;
        if (normValues.Length < size)
        {
            normValues = new long[ArrayUtil.Oversize(size, sizeof(long) )];
            if (norms == null)
            {
                DummyArrays.Fill(normValues, 1L);
            }
        }

        if (norms != null)
        {
            norms.LongValues(size, buffer.docs, normValues, 1L);
        }

        bulkScorer.Score(buffer.size, buffer.features, normValues, buffer.features);
    }
}
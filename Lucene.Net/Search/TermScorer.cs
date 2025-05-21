using Org.Apache.Lucene.Index;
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
public sealed class TermScorer : Scorer
{
    private readonly PostingsEnum postingsEnum;
    private readonly DocIdSetIterator iterator;
    private readonly LeafSimScorer docScorer;
    private readonly ImpactsDISI impactsDisi;
    private readonly MaxScoreCache maxScoreCache;
    /// <summary>
    /// Construct a {@link TermScorer} that will iterate all documents.
    /// </summary>
    public TermScorer(PostingsEnum postingsEnum, LeafSimScorer docScorer)
    {
        iterator = this.postingsEnum = postingsEnum;
        ImpactsEnum impactsEnum = new SlowImpactsEnum(postingsEnum);
        maxScoreCache = new MaxScoreCache(impactsEnum, docScorer.GetSimScorer());
        impactsDisi = null;
        this.docScorer = docScorer;
    }

    /// <summary>
    /// Construct a {@link TermScorer} that will use impacts to skip blocks of non-competitive
    /// documents.
    /// </summary>
    public TermScorer(Weight weight, ImpactsEnum impactsEnum, LeafSimScorer docScorer, bool topLevelScoringClause)
    {
        postingsEnum = impactsEnum;
        maxScoreCache = new MaxScoreCache(impactsEnum, docScorer.GetSimScorer());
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

        this.docScorer = docScorer;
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
        if (!(DocID() != DocIdSetIterator.NO_MORE_DOCS))
            Debug.Fail("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
        return docScorer.Score(postingsEnum.DocID(), postingsEnum.Freq());
    }

    public override float SmoothingScore(int docId)
    {
        return docScorer.Score(docId, 0);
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
}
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
internal sealed class ReqExclBulkScorer : BulkScorer
{
    private readonly BulkScorer req;
    private readonly DocIdSetIterator exclApproximation;
    private readonly TwoPhaseIterator exclTwoPhase;
    internal ReqExclBulkScorer(BulkScorer req, Scorer excl)
    {
        this.req = req;
        this.exclTwoPhase = excl.TwoPhaseIterator();
        if (exclTwoPhase != null)
        {
            this.exclApproximation = exclTwoPhase.approximation;
        }
        else
        {
            this.exclApproximation = excl.GetEnumerator();
        }
    }

    internal ReqExclBulkScorer(BulkScorer req, DocIdSetIterator excl)
    {
        this.req = req;
        this.exclTwoPhase = null;
        this.exclApproximation = excl;
    }

    internal ReqExclBulkScorer(BulkScorer req, TwoPhaseIterator excl)
    {
        this.req = req;
        this.exclTwoPhase = excl;
        this.exclApproximation = excl.approximation;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        int upTo = min;
        int exclDoc = exclApproximation.DocID();
        while (upTo < max)
        {
            if (exclDoc < upTo)
            {
                exclDoc = exclApproximation.Advance(upTo);
            }

            if (exclDoc == upTo)
            {
                if (exclTwoPhase == null)
                {
                    // from upTo to docIdRunEnd() are excluded, so we scored up to docIdRunEnd()
                    upTo = Math.Min(exclApproximation.DocIDRunEnd(), max);
                }
                else if (exclTwoPhase.Matches())
                {
                    // upTo is excluded (matches() just confirmed it), so skip the whole run of consecutive
                    // excluded docs at once, like the non-two-phase branch above. The default
                    // TwoPhaseIterator#docIDRunEnd() conservatively returns the current doc, so clamp to at
                    // least upTo+1 to guarantee progress when the run end is not overridden.
                    upTo = Math.Max(upTo + 1, Math.Min(exclTwoPhase.DocIDRunEnd(), max));
                }

                exclDoc = exclApproximation.NextDoc();
            }
            else
            {
                upTo = req.Score(collector, acceptDocs, upTo, Math.Min(exclDoc, max));
            }
        }

        if (upTo == max)
        {
            upTo = req.Score(collector, acceptDocs, upTo, upTo);
        }

        return upTo;
    }

    public override long Cost()
    {
        return req.Cost();
    }
}
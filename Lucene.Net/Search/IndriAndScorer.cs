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
public class IndriAndScorer : IndriDisjunctionScorer
{
    protected IndriAndScorer(IList<Scorer> subScorers, ScoreMode scoreMode, float boost) : base(subScorers, scoreMode, boost)
    {
    }

    public override float Score(IList<Scorer> subScorers)
    {
        int docId = this.DocID();
        return ScoreDoc(subScorers, docId);
    }

    public override float SmoothingScore(IList<Scorer> subScorers, int docId)
    {
        return ScoreDoc(subScorers, docId);
    }

    private float ScoreDoc(IList<Scorer> subScorers, int docId)
    {
        double score = 0;
        double boostSum = 0.0;
        foreach (Scorer scorer in subScorers)
        {
            if (scorer is IndriScorer)
            {
                IndriScorer indriScorer = (IndriScorer)(scorer);
                int scorerDocId = indriScorer.DocID();
                // If the query exists in the document, score the document
                // Otherwise, compute a smoothing score, which acts like an idf
                // for subqueries/terms
                double tempScore = 0;
                if (docId == scorerDocId)
                {
                    tempScore = indriScorer.Score();
                }
                else
                {
                    tempScore = indriScorer.SmoothingScore(docId);
                }

                tempScore *= indriScorer.GetBoost();
                score += tempScore;
                boostSum += indriScorer.GetBoost();
            }
        }

        if (boostSum == 0)
        {
            return 0;
        }
        else
        {
            return (float)((score / boostSum));
        }
    }
}
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A <see cref="Rescorer"/> that uses a provided Query to assign scores to the first-pass hits.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class QueryRescorer : Rescorer
{
    private readonly Query query;
    /// <summary>
    /// Sole constructor, passing the 2nd pass query to assign scores to the 1st pass hits.
    /// </summary>
    public QueryRescorer(Query query)
    {
        this.query = query;
    }

    /// <summary>
    /// Implement this in a subclass to combine the first pass and second pass scores. If
    /// secondPassMatches is false then the second pass query failed to match a hit from the first pass
    /// query, and you should ignore the secondPassScore.
    /// </summary>
    protected abstract float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore);
    public override TopDocs Rescore(IndexSearcher searcher, TopDocs firstPassTopDocs, int topN)
    {
        ScoreDoc[] hits = (ScoreDoc[])firstPassTopDocs.scoreDocs.Clone();
        Arrays.Sort(hits, WrapperUtils.Create<ScoreDoc>((a, b) => a.doc - b.doc));
        IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
        Query rewritten = searcher.Rewrite(query);
        Weight weight = searcher.CreateWeight(rewritten, ScoreMode.Complete, 1);
        // Now merge sort docIDs from hits, with reader's leaves:
        int hitUpto = 0;
        int readerUpto = -1;
        int endDoc = 0;
        int docBase = 0;
        Scorer scorer = null;
        while (hitUpto < hits.Length)
        {
            ScoreDoc hit = hits[hitUpto];
            int docID = hit.doc;
            LeafReaderContext readerContext = null;
            while (docID >= endDoc)
            {
                readerUpto++;
                readerContext = leaves[readerUpto];
                endDoc = readerContext.docBase + readerContext.Reader().MaxDoc();
            }

            if (readerContext != null)
            {
                // We advanced to another segment:
                docBase = readerContext.docBase;
                scorer = weight.Scorer(readerContext);
            }

            if (scorer != null)
            {
                int targetDoc = docID - docBase;
                int actualDoc = scorer.DocID();
                if (actualDoc < targetDoc)
                {
                    actualDoc = scorer.GetEnumerator().Advance(targetDoc);
                }

                if (actualDoc == targetDoc)
                {
                    // Query did match this doc:
                    hit.score = Combine(hit.score, true, scorer.Score());
                }
                else
                {
                    // Query did not match this doc:
                    if (Asserts.Enabled && !(actualDoc > targetDoc))
                        throw new InvalidOperationException("actualDoc>targetDoc");
                    hit.score = Combine(hit.score, false, 0.0F);
                }
            }
            else
            {
                // Query did not match this doc:
                hit.score = Combine(hit.score, false, 0.0F);
            }

            hitUpto++;
        }

        IComparer<ScoreDoc> sortDocComparator = WrapperUtils.Create<ScoreDoc>((a, b) =>
        {
            // Sort by score descending, then docID ascending:
            if (a.score > b.score)
            {
                return -1;
            }
            else if (a.score < b.score)
            {
                return 1;
            }
            else
            {
                // This subtraction can't overflow int
                // because docIDs are >= 0:
                return a.doc - b.doc;
            }
        });
        if (topN < hits.Length)
        {
            ArrayUtil.Select(hits, 0, hits.Length, topN, sortDocComparator);
            hits = ArrayUtil.CopyOfSubArray(hits, 0, topN);
        }

        Arrays.Sort(hits, sortDocComparator);
        return new TopDocs(firstPassTopDocs.totalHits, hits);
    }

    public override Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID)
    {
        Explanation secondPassExplanation = searcher.Explain(query, docID);
        Number secondPassScore = secondPassExplanation.IsMatch() ? secondPassExplanation.GetValue() : null;
        float score;
        if (secondPassScore == null)
        {
            score = Combine(firstPassExplanation.GetValue().FloatValue(), false, 0.0F);
        }
        else
        {
            score = Combine(firstPassExplanation.GetValue().FloatValue(), true, secondPassScore.FloatValue());
        }

        Explanation first = Explanation.Match(firstPassExplanation.GetValue(), "first pass score", firstPassExplanation);
        Explanation second;
        if (secondPassScore == null)
        {
            second = Explanation.NoMatch("no second pass score");
        }
        else
        {
            second = Explanation.Match(secondPassScore, "second pass score", secondPassExplanation);
        }

        return Explanation.Match(score, "combined first and second pass score using " + GetType(), first, second);
    }

    /// <summary>
    /// Sugar API, calling {#rescore} using a simple linear combination of firstPassScore + weight *
    /// secondPassScore
    /// </summary>
    public static TopDocs Rescore(IndexSearcher searcher, TopDocs topDocs, Query query, double weight, int topN)
    {
        return new AnonymousQueryRescorer(query, weight).Rescore(searcher, topDocs, topN);
    }

    private sealed class AnonymousQueryRescorer : QueryRescorer
    {
        protected override float Combine(float firstPassScore, bool secondPassMatches, float secondPassScore)
        {
            float score = firstPassScore;
            if (secondPassMatches)
            {
                score += (float)(weight * secondPassScore);
            }

            return score;
        }

        private readonly double weight;
        public AnonymousQueryRescorer(Query query, double weight) : base(query)
        {
            this.weight = weight;
        }
    }
}

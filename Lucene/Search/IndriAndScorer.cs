namespace Lucene.Search;

/// <summary>
/// Combines scores of subscorers. If a subscorer does not contain the docId, a smoothing score is
/// calculated for that document/subscorer combination.
/// </summary>
public class IndriAndScorer : IndriDisjunctionScorer
{
    internal IndriAndScorer(IList<Scorer> subScorers, ScoreMode scoreMode, float boost) : base(subScorers, scoreMode, boost)
    {
    }

    internal override float Score(IList<Scorer> subScorers)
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
            if (scorer is IndriScorer indriScorer)
            {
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
            return (float)(score / boostSum);
        }
    }
}

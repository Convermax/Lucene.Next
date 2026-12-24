using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A Weight that has a constant score equal to the boost of the wrapped query. This is typically
/// useful when building queries which do not produce meaningful scores and are mostly useful for
/// filtering.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class ConstantScoreWeight : Weight
{
    private readonly float score;
    protected ConstantScoreWeight(Query query, float score) : base(query)
    {
        this.score = score;
    }

    /// <summary>
    /// Return the score produced by this <see cref="Weight"/>.
    /// </summary>
    protected internal float Score()
    {
        return score;
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        Scorer s = Scorer(context);
        bool exists;
        if (s == null)
        {
            exists = false;
        }
        else
        {
            TwoPhaseIterator twoPhase = s.TwoPhaseIterator();
            if (twoPhase == null)
            {
                exists = s.GetEnumerator().Advance(doc) == doc;
            }
            else
            {
                exists = twoPhase.Approximation().Advance(doc) == doc && twoPhase.Matches();
            }
        }

        if (exists)
        {
            return Explanation.Match(score, GetQuery().ToString() + (score == 1F ? "" : "^" + JavaText.Format(score)));
        }
        else
        {
            return Explanation.NoMatch(GetQuery().ToString() + " doesn't match id " + doc);
        }
    }
}

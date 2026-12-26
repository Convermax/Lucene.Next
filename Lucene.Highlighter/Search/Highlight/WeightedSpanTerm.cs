namespace Lucene.Search.Highlight;

/// <summary>
/// Lightweight class to hold term, weight, and positions used for scoring this term.
/// </summary>
public class WeightedSpanTerm : WeightedTerm
{
    internal bool positionSensitive;
    private IList<PositionSpan> positionSpans = new List<PositionSpan>();

    public WeightedSpanTerm(float weight, string term) : base(weight, term)
    {
        this.positionSpans = new List<PositionSpan>();
    }

    public WeightedSpanTerm(float weight, string term, bool positionSensitive) : base(weight, term)
    {
        this.positionSensitive = positionSensitive;
    }

    /// <summary>
    /// Checks to see if this term is valid at <c>position</c>.
    /// </summary>
    /// <param name="position">to check against valid term positions</param>
    /// <returns>true iff this term is a hit at this position</returns>
    public virtual bool CheckPosition(int position)
    {
        // There would probably be a slight speed improvement if PositionSpans
        // where kept in some sort of priority queue - that way this method
        // could
        // bail early without checking each PositionSpan.
        IEnumerator<PositionSpan> positionSpanIt = positionSpans.GetEnumerator();

        while (positionSpanIt.MoveNext())
        {
            PositionSpan posSpan = positionSpanIt.Current;

            if (((position >= posSpan.start) && (position <= posSpan.end)))
            {
                return true;
            }
        }

        return false;
    }

    public virtual void AddPositionSpans(IList<PositionSpan> positionSpans)
    {
        this.positionSpans.AddAll(positionSpans);
    }

    public virtual bool IsPositionSensitive
    {
        get => positionSensitive;
        set => this.positionSensitive = value;
    }

    public virtual IList<PositionSpan> PositionSpans => positionSpans;
}

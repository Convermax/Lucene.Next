namespace Lucene.Queries.Intervals;

internal abstract class RelativeIterator : IntervalIterator
{
    internal readonly IntervalIterator a;
    internal readonly IntervalIterator b;
    internal bool bpos;
    internal RelativeIterator(IntervalIterator a, IntervalIterator b)
    {
        this.a = a;
        this.b = b;
    }

    public override int DocID => a.DocID;

    public override int NextDoc()
    {
        int doc = a.NextDoc();
        Reset();
        return doc;
    }

    public override int Advance(int target)
    {
        int doc = a.Advance(target);
        Reset();
        return doc;
    }

    public override long Cost => a.Cost;

    protected virtual void Reset()
    {
        int doc = a.DocID;
        bpos = b.DocID == doc || (b.DocID < doc && b.Advance(doc) == doc);
    }

    public override int Start => a.Start;

    public override int End => a.End;

    public override int Gaps => a.Gaps;

    public override float MatchCost => a.MatchCost + b.MatchCost;
}

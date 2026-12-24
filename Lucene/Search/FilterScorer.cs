using Lucene.Util;

namespace Lucene.Search;

public abstract class FilterScorer : Scorer, Unwrappable<Scorer>
{
    protected readonly Scorer @in;
    /// <summary>
    /// Create a new FilterScorer with a specific weight
    /// </summary>
    /// <param name = "in">the {@link Scorer} to wrap</param>
    public FilterScorer(Scorer @in)
    {
        if (@in == null)
        {
            throw new NullReferenceException("wrapped Scorer must not be null");
        }

        this.@in = @in;
    }

    public override float Score()
    {
        return @in.Score();
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return @in.TwoPhaseIterator();
    }

    public virtual Scorer Unwrap()
    {
        return @in;
    }
}

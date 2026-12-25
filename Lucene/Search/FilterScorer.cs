using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A <c>FilterScorer</c> contains another <c>Scorer</c>, which it uses as its basic source of
/// data, possibly transforming the data along the way or providing additional functionality. The
/// class <c>FilterScorer</c> itself simply implements all abstract methods of <c>Scorer</c> with
/// versions that pass all requests to the contained scorer. Subclasses of <c>FilterScorer</c> may
/// further override some of these methods and may also provide additional methods and fields.
/// </summary>
public abstract class FilterScorer : Scorer, IUnwrappable<Scorer>
{
    protected readonly Scorer @in;
    /// <summary>
    /// Create a new FilterScorer with a specific weight
    /// </summary>
    /// <param name="in">the <see cref="Scorer"/> to wrap</param>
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

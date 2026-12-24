namespace Lucene.Search;

/// <summary>
/// Wrapper around a <see cref="DocIdSetIterator"/>.
/// </summary>
public class FilterDocIdSetIterator : DocIdSetIterator
{
    /// <summary>
    /// Wrapped instance.
    /// </summary>
    protected readonly DocIdSetIterator @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FilterDocIdSetIterator(DocIdSetIterator @in)
    {
        this.@in = @in;
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }
}

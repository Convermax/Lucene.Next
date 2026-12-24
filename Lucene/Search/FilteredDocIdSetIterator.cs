namespace Lucene.Search;

/// <summary>
/// Abstract decorator class of a DocIdSetIterator implementation that provides on-demand
/// filter/validation mechanism on an underlying DocIdSetIterator.
/// </summary>
public abstract class FilteredDocIdSetIterator : AbstractDocIdSetIterator
{
    protected DocIdSetIterator _innerIter;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "innerIter">Underlying DocIdSetIterator.</param>
    public FilteredDocIdSetIterator(DocIdSetIterator innerIter)
    {
        if (innerIter == null)
        {
            throw new ArgumentException("null iterator");
        }

        _innerIter = innerIter;
        doc = -1;
    }

    /// <summary>
    /// Return the wrapped <see cref="DocIdSetIterator"/>.
    /// </summary>
    public virtual DocIdSetIterator GetDelegate()
    {
        return _innerIter;
    }

    /// <summary>
    /// Validation method to determine whether a docid should be in the result set.
    /// </summary>
    /// <param name="doc">docid to be tested</param>
    /// <returns>true if input docid should be in the result set, false otherwise.</returns>
    /// <remarks>See <c>FilteredDocIdSetIterator(DocIdSetIterator)</c></remarks>
    protected abstract bool Match(int doc);
    public override int NextDoc()
    {
        while ((doc = _innerIter.NextDoc()) != NO_MORE_DOCS)
        {
            if (Match(doc))
            {
                return doc;
            }
        }

        return doc;
    }

    public override int Advance(int target)
    {
        doc = _innerIter.Advance(target);
        if (doc != NO_MORE_DOCS)
        {
            if (Match(doc))
            {
                return doc;
            }
            else
            {
                while ((doc = _innerIter.NextDoc()) != NO_MORE_DOCS)
                {
                    if (Match(doc))
                    {
                        return doc;
                    }
                }

                return doc;
            }
        }

        return doc;
    }

    public override long Cost()
    {
        return _innerIter.Cost();
    }
}

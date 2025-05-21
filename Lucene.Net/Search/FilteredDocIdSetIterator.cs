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
public abstract class FilteredDocIdSetIterator : DocIdSetIterator
{
    protected DocIdSetIterator _innerIter;
    private int doc;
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
    /// Return the wrapped {@link DocIdSetIterator}.
    /// </summary>
    public virtual DocIdSetIterator GetDelegate()
    {
        return _innerIter;
    }

    /// <summary>
    /// Validation method to determine whether a docid should be in the result set.
    /// </summary>
    /// <param name = "doc">docid to be tested</param>
    /// <returns>true if input docid should be in the result set, false otherwise.</returns>
    /// <remarks>@see#FilteredDocIdSetIterator(DocIdSetIterator)</remarks>
    protected abstract bool Match(int doc);
    public override int DocID()
    {
        return doc;
    }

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
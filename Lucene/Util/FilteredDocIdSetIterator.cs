using Lucene.Search;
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

namespace Lucene.Util;
internal sealed class FilteredDocIdSetIterator : DocIdSetIterator
{
    private readonly int maxDoc;
    private readonly int cost;
    private readonly Func<int, bool> predicate;
    private int doc = -1;
    /// <summary>
    /// Creates a filtered iterator over documents.
    /// </summary>
    /// <param name = "maxDoc">the maximum document ID (exclusive)</param>
    /// <param name = "cost">the expected number of documents to return</param>
    /// <param name = "predicate">predicate to test each document ID; returns {@code true} if document should be
    ///     included in iteration</param>
    internal FilteredDocIdSetIterator(int maxDoc, int cost, Func<int, bool> predicate)
    {
        this.maxDoc = maxDoc;
        this.cost = cost;
        this.predicate = predicate;
    }

    public override int DocID()
    {
        return doc;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target >= maxDoc)
        {
            doc = NO_MORE_DOCS;
            return doc;
        }

        doc = target;
        while (doc < maxDoc)
        {
            if (predicate.Test(doc))
            {
                return doc;
            }

            doc++;
        }

        doc = NO_MORE_DOCS;
        return doc;
    }

    public override long Cost()
    {
        return cost;
    }
}
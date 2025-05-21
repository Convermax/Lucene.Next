using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Search.Comparators;
public class MinDocIterator : DocIdSetIterator
{
    internal readonly int segmentMinDoc;
    internal readonly int maxDoc;
    internal int doc = -1;
    internal MinDocIterator(int segmentMinDoc, int maxDoc)
    {
        this.segmentMinDoc = segmentMinDoc;
        this.maxDoc = maxDoc;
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
        if (!(target > doc))
            Debug.Fail("target>doc");
        if (doc == -1)
        {
            // skip directly to minDoc
            doc = Math.Max(target, segmentMinDoc);
        }
        else
        {
            doc = target;
        }

        if (doc >= maxDoc)
        {
            doc = NO_MORE_DOCS;
        }

        return doc;
    }

    public override long Cost()
    {
        return maxDoc - segmentMinDoc;
    }
}
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Tests.Search;
public sealed class AssertingAcceptDocs : AcceptDocs
{
    /// <summary>
    /// Wrap the given {@link AcceptDocs} with assertions.
    /// </summary>
    public static AcceptDocs Wrap(AcceptDocs acceptDocs)
    {
        if (acceptDocs is AssertingAcceptDocs assertingAcceptDocs)
        {
            return assertingAcceptDocs;
        }
        else
        {
            return new AssertingAcceptDocs(acceptDocs);
        }
    }

    private readonly AcceptDocs acceptDocs;
    private readonly ThreadWrapper creationThread = Thread.CurrentThread;
    private AssertingAcceptDocs(AcceptDocs acceptDocs)
    {
        this.acceptDocs = acceptDocs;
    }

    public override Bits Bits()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
            throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
        return acceptDocs.Bits();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
            throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
        DocIdSetIterator iterator = acceptDocs.GetEnumerator();
        if (Asserts.Enabled && !(iterator.DocID() == -1))
            throw new InvalidOperationException("Iterator must be unpositioned");
        return iterator;
    }

    public override int Cost()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
            throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
        return acceptDocs.Cost();
    }
}
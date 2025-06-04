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

namespace Lucene.Search;
public abstract class DocIdSet : Accountable
{
    /// <summary>
    /// An empty {@code DocIdSet} instance
    /// </summary>
    public static readonly DocIdSet EMPTY = new AnonymousDocIdSet();
    private sealed class AnonymousDocIdSet : DocIdSet
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.Empty();
        }

        public override long RamBytesUsed()
        {
            return 0L;
        }
    }

    /// <summary>
    /// Provides a {@link DocIdSetIterator} to access the set. This implementation can return <code>
    /// null</code> if there are no docs that match.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    public abstract long RamBytesUsed();
}
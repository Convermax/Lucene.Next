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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public abstract class LongValues
{
    /// <summary>
    /// An instance that returns the provided value.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.LongValues IDENTITY = new AnonymousOrgApacheLuceneSearchLongValues();
    private sealed class AnonymousOrgApacheLuceneSearchLongValues : Org.Apache.Lucene.Search.LongValues
    {
        public long Get(long index)
        {
            return index;
        }

        public override bool AdvanceExact(int doc)
        {
            throw new NotImplementedException();
        }

        public override long LongValue()
        {
            throw new NotImplementedException();
        }
    }

    public static readonly Org.Apache.Lucene.Search.LongValues ZEROES = new AnonymousOrgApacheLuceneSearchLongValues1();
    private sealed class AnonymousOrgApacheLuceneSearchLongValues1 : Org.Apache.Lucene.Search.LongValues
    {
        public long Get(long index)
        {
            return 0;
        }

        public override bool AdvanceExact(int doc)
        {
            throw new NotImplementedException();
        }

        public override long LongValue()
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Get value at <code>index</code>.
    /// </summary>
    public abstract long Get(long index);
}
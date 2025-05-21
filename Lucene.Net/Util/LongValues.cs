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

namespace Org.Apache.Lucene.Util;
public abstract class LongValues
{
    /// <summary>
    /// An instance that returns the provided value.
    /// </summary>
    public static readonly Org.Apache.Lucene.Util.LongValues IDENTITY = new AnonymousOrgApacheLuceneUtilLongValues();
    private sealed class AnonymousOrgApacheLuceneUtilLongValues : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return index;
        }
    }

    public static readonly Org.Apache.Lucene.Util.LongValues ZEROES = new AnonymousOrgApacheLuceneUtilLongValues1();
    private sealed class AnonymousOrgApacheLuceneUtilLongValues1 : Org.Apache.Lucene.Util.LongValues
    {
        public override long Get(long index)
        {
            return 0;
        }
    }

    /// <summary>
    /// Get value at <code>index</code>.
    /// </summary>
    public abstract long Get(long index);
    public long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestMergeRateLimiter : LuceneTestCase
{
    public virtual void TestInitDefaults()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        w.Dispose();
        MergeRateLimiter rateLimiter = new MergeRateLimiter(new MergePolicy.OneMergeProgress());
        AssertEquals(Double.POSITIVE_INFINITY, rateLimiter.GetMBPerSec(), 0.0);
        AssertTrue(rateLimiter.GetMinPauseCheckBytes() > 0);
        dir.Dispose();
    }
}
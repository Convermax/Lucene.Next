using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Search;
public class AssertingIndexSearcher : IndexSearcher
{
    internal readonly Random random;
    public AssertingIndexSearcher(Random random, IndexReader r) : base(r)
    {
        this.random = new Random(random.NextLong());
    }

    public AssertingIndexSearcher(Random random, IndexReaderContext context) : base(context)
    {
        this.random = new Random(random.NextLong());
    }

    public AssertingIndexSearcher(Random random, IndexReader r, ExecutorService ex) : base(r, ex)
    {
        this.random = new Random(random.NextLong());
    }

    public AssertingIndexSearcher(Random random, IndexReaderContext context, ExecutorService ex) : base(context, ex)
    {
        this.random = new Random(random.NextLong());
    }

    public override Weight CreateWeight(Query query, ScoreMode scoreMode, float boost)
    {
        // this adds assertions to the inner weights/scorers too
        return new AssertingWeight(random, base.CreateWeight(query, scoreMode, boost), scoreMode);
    }

    public override Query Rewrite(Query original)
    {
        // TODO: use the more sophisticated QueryUtils.check sometimes!
        QueryUtils.Check(original);
        Query rewritten = base.Rewrite(original);
        QueryUtils.Check(rewritten);
        return rewritten;
    }

    protected override void Search(LeafReaderContextPartition[] leaves, Weight weight, Collector collector)
    {
        if (!(weight is AssertingWeight))
            Debug.Fail("weightisAssertingWeight");
        AssertingCollector assertingCollector = AssertingCollector.Wrap(collector);
        base.Search(leaves, weight, assertingCollector);
        if (!(assertingCollector.hasFinishedCollectingPreviousLeaf))
            Debug.Fail("assertingCollector.hasFinishedCollectingPreviousLeaf");
    }

    public override string ToString()
    {
        return "AssertingIndexSearcher(" + base.ToString() + ")";
    }
}
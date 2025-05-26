using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
public class ScorerIndexSearcher : IndexSearcher
{
    /// <summary>
    /// Creates a searcher searching the provided index. Search on individual segments will be run in
    /// the provided {@link Executor}.
    /// </summary>
    /// <remarks>@seeIndexSearcher#IndexSearcher(IndexReader, Executor)</remarks>
    public ScorerIndexSearcher(IndexReader r, Executor executor) : base(r, executor)
    {
    }

    /// <summary>
    /// Creates a searcher searching the provided index.
    /// </summary>
    /// <remarks>@seeIndexSearcher#IndexSearcher(IndexReader)</remarks>
    public ScorerIndexSearcher(IndexReader r) : base(r)
    {
    }

    protected override void SearchLeaf(LeafReaderContext ctx, int minDocId, int maxDocId, Weight weight, Collector collector)
    {
        // the default slices method does not create segment partitions, and we don't provide an
        // executor to this searcher in our codebase, so we should not run into this problem. This class
        // can though be used externally, hence it is better to provide a clear and hard error.
        if (minDocId != 0 || maxDocId != DocIdSetIterator.NO_MORE_DOCS)
        {
            throw new InvalidOperationException("intra-segment concurrency is not supported by this searcher");
        }

        // we force the use of Scorer (not BulkScorer) to make sure
        // that the scorer passed to LeafCollector.setScorer supports
        // Scorer.getChildren
        Scorer scorer = weight.Scorer(ctx);
        if (scorer != null)
        {
            DocIdSetIterator iterator = scorer.GetEnumerator();
            LeafCollector leafCollector = collector.GetLeafCollector(ctx);
            leafCollector.SetScorer(scorer);
            Bits liveDocs = ctx.Reader().GetLiveDocs();
            for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
            {
                if (liveDocs == null || liveDocs[doc])
                {
                    leafCollector.Collect(doc);
                }
            }
        }
    }
}
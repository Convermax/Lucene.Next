using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestForTooMuchCloning : LuceneTestCase
{
    // during merging and searching:
    public virtual void Test()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        TieredMergePolicy tmp = new TieredMergePolicy();
        tmp.SetMaxMergeAtOnce(2);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(new FilterMergePolicy(tmp)));
        int numDocs = 20;
        for (int docs = 0; docs < numDocs; docs++)
        {
            StringBuilder sb = new StringBuilder();
            for (int terms = 0; terms < 100; terms++)
            {
                sb.Append(TestUtil.RandomRealisticUnicodeString(Random()));
                sb.Append(' ');
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new TextField("field", sb.ToString(), Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        // System.out.println("merge clone count=" + cloneCount);
        AssertTrue("too many calls to IndexInput.clone during merging: " + dir.GetInputCloneCount(), dir.GetInputCloneCount() < 500);
        IndexSearcher s = NewSearcher(r);
        // important: set this after newSearcher, it might have run checkindex
        int cloneCount = dir.GetInputCloneCount();
        // across all terms;
        TopDocs hits = s.Search(new TermRangeQuery("field", new BytesRef(), new BytesRef("\uffff"), true, true), 10);
        AssertTrue(hits.totalHits.Value() > 0);
        int queryCloneCount = dir.GetInputCloneCount() - cloneCount;
        // perform.
        AssertTrue("too many calls to IndexInput.clone during TermRangeQuery: " + queryCloneCount, queryCloneCount <= Math.Max(s.GetLeafContexts().Count, s.GetSlices().Length) * 5);
        r.Dispose();
        dir.Dispose();
    }
}
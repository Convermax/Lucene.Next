using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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
public class TestForceMergeForever : LuceneTestCase
{
    // Just counts how many merges are done
    private class MyIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        internal AtomicInt32 mergeCount = new AtomicInt32();
        private bool first;
        public MyIndexWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf) : base(dir, conf)
        {
        }

        protected override void Merge(MergePolicy.OneMerge merge)
        {
            if (merge.maxNumSegments != -1 && (first || merge.segments.Count == 1))
            {
                first = false;
                if (VERBOSE)
                {
                    System.@out.Println("TEST: maxNumSegments merge");
                }

                mergeCount.IncrementAndGet();
            }

            base.Merge(merge);
        }
    }

    public virtual void Test()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        // SMS can cause this test to run indefinitely long:
        iwc.SetMergeScheduler(new ConcurrentMergeScheduler());
        MyIndexWriter w = new MyIndexWriter(d, iwc);
        // Try to make an index that requires merging:
        w.GetConfig().SetMaxBufferedDocs(TestUtil.NextInt(Random(), 2, 11));
        int numStartDocs = AtLeast(20);
        LineFileDocs docs = new LineFileDocs(Random());
        for (int docIDX = 0; docIDX < numStartDocs; docIDX++)
        {
            w.AddDocument(docs.NextDoc());
        }

        MergePolicy mp = w.GetConfig().GetMergePolicy();
        int mergeAtOnce = 1 + w.CloneSegmentInfos().Count();
        if (mp is TieredMergePolicy)
        {
            ((TieredMergePolicy)(mp)).SetMaxMergeAtOnce(mergeAtOnce);
        }
        else if (mp is LogMergePolicy)
        {
            ((LogMergePolicy)(mp)).SetMergeFactor(mergeAtOnce);
        }
        else
        {
            // skip test
            w.Dispose();
            d.Dispose();
            return;
        }

        AtomicBoolean doStop = new AtomicBoolean();
        w.GetConfig().SetMaxBufferedDocs(2);
        ThreadWrapper t = new AnonymousThreadWrapper(doStop, w, numStartDocs, docs);
        t.Start();
        w.ForceMerge(1);
        doStop.Set(true);
        t.Join();
        AssertTrue("merge count is " + w.mergeCount.Get(), w.mergeCount.Get() <= 1);
        w.Dispose();
        d.Dispose();
        docs.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                while (doStop.Get() == false)
                {
                    w.UpdateDocument(new Term("docid", "" + Random().NextInt(numStartDocs)), docs.NextDoc());
                    // Force deletes to apply
                    DirectoryReader.Open(w).Dispose();
                }
            }
            catch (Exception t)
            {
                throw new Exception(t);
            }
        }

        private readonly AtomicBoolean doStop;
        private readonly MyIndexWriter w;
        private readonly int numStartDocs;
        private readonly LineFileDocs docs;
        public AnonymousThreadWrapper(AtomicBoolean doStop, MyIndexWriter w, int numStartDocs, LineFileDocs docs)
        {
            this.doStop = doStop;
            this.w = w;
            this.numStartDocs = numStartDocs;
            this.docs = docs;
        }
    }
}

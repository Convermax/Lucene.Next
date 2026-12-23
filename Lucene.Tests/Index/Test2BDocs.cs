using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Index;
[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.HOUR)]
[Monster("Takes ~30min")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BDocs : LuceneTestCase
{
    // indexes int.MaxValue docs with indexed field(s)
    public virtual void DoTest2BDocs()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BDocs"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec(false)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field field = new Lucene.Document.Field("f1", "a", StringField.TYPE_NOT_STORED);
        doc.Add(field);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            w.AddDocument(doc);
            if (i % (10 * 1000 * 1000) == 0)
            {
                DummySystem.@out.Println("indexed: " + i);
                DummySystem.@out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        DummySystem.@out.Println("verifying...");
        DummySystem.@out.Flush();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        BytesRef term = new BytesRef(1);
        term.bytes[0] = (byte)('a');
        term.length = 1;
        long skips = 0;
        Random rnd = Random();
        long start = DummySystem.NanoTime();
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            int lim = context.Reader().MaxDoc();
            Terms terms = reader.Terms("f1");
            for (int i = 0; i < 10000; i++)
            {
                Lucene.Index.TermsEnum te = terms.GetEnumerator();
                AssertTrue(te.SeekExact(term));
                PostingsEnum docs = te.Postings(null);
                // skip randomly through the term
                for (int target = -1;;)
                {
                    int maxSkipSize = lim - target + 1;
                    // do a smaller skip half of the time
                    if (rnd.NextBoolean())
                    {
                        maxSkipSize = Math.Min(256, maxSkipSize);
                    }

                    int newTarget = target + rnd.NextInt(maxSkipSize) + 1;
                    if (newTarget >= lim)
                    {
                        // we already skipped to end, so break.
                        if (target + 1 >= lim)
                            break;
                        // skip to end
                        newTarget = lim - 1;
                    }

                    target = newTarget;
                    int res = docs.Advance(target);
                    if (res == PostingsEnum.NO_MORE_DOCS)
                        break;
                    AssertTrue(res >= target);
                    skips++;
                    target = res;
                }
            }
        }

        r.Dispose();
        dir.Dispose();
        long end = DummySystem.NanoTime();
        DummySystem.@out.Println("Skip count=" + skips + " seconds=" + TimeUnit.NANOSECONDS.ToSeconds(end - start));
        if (Asserts.Enabled && !(skips > 0))
            throw new InvalidOperationException("skips>0");
    }
}
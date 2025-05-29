using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.HOUR)]
[Monster("Takes ~30min")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BDocs : LuceneTestCase
{
    // indexes int.MaxValue docs with indexed field(s)
    public virtual void Test2BDocs()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BDocs"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(false, 10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("f1", "a", StringField.TYPE_NOT_STORED);
        doc.Add(field);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            w.AddDocument(doc);
            if (i % (10 * 1000 * 1000) == 0)
            {
                System.@out.Println("indexed: " + i);
                System.@out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        System.@out.Println("verifying...");
        System.@out.Flush();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        BytesRef term = new BytesRef(1);
        term.bytes[0] = (byte)('a');
        term.length = 1;
        long skips = 0;
        Random rnd = Random();
        long start = System.NanoTime();
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            int lim = context.Reader().MaxDoc();
            Terms terms = reader.Terms("f1");
            for (int i = 0; i < 10000; i++)
            {
                Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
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
        long end = System.NanoTime();
        System.@out.Println("Skip count=" + skips + " seconds=" + TimeUnit.NANOSECONDS.ToSeconds(end - start));
        if (!(skips > 0))
            Debug.Fail("skips>0");
    }
}
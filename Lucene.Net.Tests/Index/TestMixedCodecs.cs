using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
public class TestMixedCodecs : LuceneTestCase
{
    public virtual void Test()
    {
        int NUM_DOCS = AtLeast(1000);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = null;
        int docsLeftInThisSegment = 0;
        int docUpto = 0;
        while (docUpto < NUM_DOCS)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: " + docUpto + " of " + NUM_DOCS);
            }

            if (docsLeftInThisSegment == 0)
            {
                Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
                if (Random().NextBoolean())
                {
                    // Make sure we aggressively mix in SimpleText
                    // since it has different impls for all codec
                    // formats...
                    iwc.SetCodec(Codec.ForName("SimpleText"));
                }

                if (w != null)
                {
                    w.Dispose();
                }

                w = new RandomIndexWriter(Random(), dir, iwc);
                docsLeftInThisSegment = TestUtil.NextInt(Random(), 10, 100);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("id", String.ValueOf(docUpto), Field.Store.YES));
            w.AddDocument(doc);
            docUpto++;
            docsLeftInThisSegment--;
        }

        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now delete...");
        }

        // Random delete half the docs:
        HashSet<int> deleted = new HashSet();
        while (deleted.Count < NUM_DOCS / 2)
        {
            int toDelete = Random().NextInt(NUM_DOCS);
            if (!deleted.Contains(toDelete))
            {
                deleted.Add(toDelete);
                w.DeleteDocuments(new Term("id", String.ValueOf(toDelete)));
                if (Random().NextInt(17) == 6)
                {
                    IndexReader r = w.GetReader();
                    AssertEquals(NUM_DOCS - deleted.Count, r.NumDocs());
                    r.Dispose();
                }
            }
        }

        w.Dispose();
        dir.Dispose();
    }
}
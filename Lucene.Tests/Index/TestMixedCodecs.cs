using J2N;
using Lucene.Codecs;
using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestMixedCodecs : LuceneTestCase
{
    public virtual void Test()
    {
        int NUM_DOCS = AtLeast(1000);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = null;
        int docsLeftInThisSegment = 0;
        int docUpto = 0;
        while (docUpto < NUM_DOCS)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: " + docUpto + " of " + NUM_DOCS);
            }

            if (docsLeftInThisSegment == 0)
            {
                Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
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

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", Convert.ToString(docUpto), Field.Store.YES));
            w.AddDocument(doc);
            docUpto++;
            docsLeftInThisSegment--;
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: now delete...");
        }

        // Random delete half the docs:
        HashSet<int> deleted = new HashSet<int>();
        while (deleted.Count < NUM_DOCS / 2)
        {
            int toDelete = Random().NextInt(NUM_DOCS);
            if (!deleted.Contains(toDelete))
            {
                deleted.Add(toDelete);
                w.DeleteDocuments(new Term("id", Convert.ToString(toDelete)));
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

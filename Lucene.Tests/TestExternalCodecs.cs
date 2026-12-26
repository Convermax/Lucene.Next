using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene;

public class TestExternalCodecs : LuceneTestCase
{
    private sealed class CustomPerFieldCodec : AssertingCodec
    {
        private readonly PostingsFormat ramFormat = Codecs.PostingsFormat.ForName("RAMOnly");
        private readonly PostingsFormat defaultFormat = TestUtil.GetDefaultPostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if (field.Equals("field2") || field.Equals("field1") || field.Equals("id"))
            {
                return defaultFormat;
            }
            else
            {
                return ramFormat;
            }
        }
    }

    // tests storing "id" and "field2" fields as pulsing codec,
    // whose term sort is backwards unicode code point, and
    // storing "field1" as a custom entirely-in-RAM codec
    public virtual void TestPerFieldCodec()
    {
        int NUM_DOCS = AtLeast(173);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        BaseDirectoryWrapper dir = NewDirectory();
        // we use a custom codec provider
        dir.SetCheckIndexOnClose(false);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Codec = new CustomPerFieldCodec();
        iwc.MergePolicy = NewLogMergePolicy(3);
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        // uses default codec:
        doc.Add(NewTextField("field1", "this field uses the standard codec as the test", Field.Store.No));
        // uses memory codec:
        Field field2 = NewTextField("field2", "this field uses the memory codec as the test", Field.Store.No);
        doc.Add(field2);
        Field idField = NewStringField("id", "", Field.Store.No);
        doc.Add(idField);
        for (int i = 0; i < NUM_DOCS; i++)
        {
            idField.SetStringValue("" + i);
            w.AddDocument(doc);
            if ((i + 1) % 10 == 0)
            {
                w.Commit();
            }
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now delete id=77");
        }

        w.DeleteDocuments(new Term("id", "77"));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(NUM_DOCS - 1, r.NumDocs);
        IndexSearcher s = NewSearcher(r);
        AssertEquals(NUM_DOCS - 1, s.Count(new TermQuery(new Term("field1", "standard"))));
        AssertEquals(NUM_DOCS - 1, s.Count(new TermQuery(new Term("field2", "memory"))));
        r.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now delete 2nd doc");
        }

        w.DeleteDocuments(new Term("id", "44"));
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now force merge");
        }

        w.ForceMerge(1);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now open reader");
        }

        r = DirectoryReader.Open(w);
        AssertEquals(NUM_DOCS - 2, r.MaxDoc);
        AssertEquals(NUM_DOCS - 2, r.NumDocs);
        s = NewSearcher(r);
        AssertEquals(NUM_DOCS - 2, s.Count(new TermQuery(new Term("field1", "standard"))));
        AssertEquals(NUM_DOCS - 2, s.Count(new TermQuery(new Term("field2", "memory"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "76"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "77"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "44"))));
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now close NRT reader");
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}

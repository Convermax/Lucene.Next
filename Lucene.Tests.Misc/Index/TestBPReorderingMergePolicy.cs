using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Misc.Index;

public class TestBPReorderingMergePolicy : LuceneTestCase
{
    internal AbstractBPReorderer reorderer;
    [Before]
    public override void SetUp()
    {
        base.SetUp();
        if (Random().NextBoolean())
        {
            BPIndexReorderer bpIndexReorderer = new BPIndexReorderer();
            bpIndexReorderer.SetMinDocFreq(2);
            reorderer = bpIndexReorderer;
        }
        else
        {
            BpVectorReorderer bpVectorReorderer = new BpVectorReorderer("vector");
            reorderer = bpVectorReorderer;
        }

        reorderer.SetMinPartitionSize(2);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestReorderOnMerge()
    {
        Directory dir1 = NewDirectory();
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w1 = new IndexWriter(dir1, iwc);
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        IndexWriterConfig iwc1 = NewIndexWriterConfig();
        iwc1.MergePolicy = mp;
        IndexWriter w2 = new IndexWriter(dir2, iwc1);
        Document doc = new Document();
        StringField idField = new StringField("id", "", Field.Store.Yes);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.Yes);
        doc.Add(bodyField);
        KnnFloatVectorField vectorField = new KnnFloatVectorField("vector", new float[] { 0 });
        doc.Add(vectorField);
        for (int i = 0; i < 1000; ++i)
        {
            idField.SetStringValue(Convert.ToString(i));
            int intValue = i % 2 == 0 ? 0 : i % 10;
            bodyField.SetStringValue(Convert.ToString(intValue));
            vectorField.SetVectorValue(new float[] { intValue });
            w1.AddDocument(doc);
            w2.AddDocument(doc);
            if (i % 10 == 0)
            {
                w1.DeleteDocuments(new Term("id", Convert.ToString(i / 3)));
                w2.DeleteDocuments(new Term("id", Convert.ToString(i / 3)));
            }

            if (i % 3 == 0)
            {
                DirectoryReader.Open(w2).Dispose();
            }
        }

        w1.ForceMerge(1);
        w2.ForceMerge(1);
        IndexReader reader1 = DirectoryReader.Open(w1);
        IndexReader reader2 = DirectoryReader.Open(w2);
        AssertEquals(reader1.MaxDoc, reader2.MaxDoc);
        StoredFields storedFields1 = reader1.GetStoredFields();
        StoredFields storedFields2 = reader2.GetStoredFields();
        // Check that data is consistent
        for (int i = 0; i < reader1.MaxDoc; ++i)
        {
            Document doc1 = storedFields1.GetDocument(i);
            string id = doc1["id"];
            string body = doc1["body"];
            PostingsEnum pe = reader2.Leaves[0].Reader.GetPostings(new Term("id", id));
            AssertNotNull(pe);
            int docID2 = pe.NextDoc();
            AssertNotEquals(DocIdSetIterator.NoMoreDocs, docID2);
            AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
            Document doc2 = storedFields2.GetDocument(docID2);
            AssertEquals(id, doc2["id"]);
            AssertEquals(body, doc2["body"]);
        }

        // Check that reader2 actually got reordered. This can only happen due to BPIndexReorderer since
        // it uses a log merge-policy under the hood, which only merges adjacent segments.
        bool reordered = false;
        int previousId = -1;
        for (int i = 0; i < reader2.MaxDoc; ++i)
        {
            Document doc2 = storedFields2.GetDocument(i);
            string idString = doc2["id"];
            int id = int.Parse(idString);
            if (id < previousId)
            {
                reordered = true;
                break;
            }

            previousId = id;
        }

        AssertTrue(reordered);
        SegmentReader sr = (SegmentReader)reader2.Leaves[0].Reader;
        string reorderedString = sr.SegmentInfo.Info.Diagnostics[BPReorderingMergePolicy.Reordered];
        AssertEquals("true", reorderedString);
        IOUtils.Dispose(reader1, reader2, w1, w2, dir1, dir2);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestReorderOnAddIndexes()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w1 = new IndexWriter(dir1, iwc);
        Document doc = new Document();
        StringField idField = new StringField("id", "", Field.Store.Yes);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.Yes);
        doc.Add(bodyField);
        KnnFloatVectorField vectorField = new KnnFloatVectorField("vector", new float[] { 0 });
        doc.Add(vectorField);
        for (int i = 0; i < 1000; ++i)
        {
            idField.SetStringValue(Convert.ToString(i));
            int intValue = i % 2 == 0 ? 0 : i % 10;
            bodyField.SetStringValue(Convert.ToString(intValue));
            vectorField.SetVectorValue(new float[] { intValue });
            w1.AddDocument(doc);
            if (i % 3 == 0)
            {
                DirectoryReader.Open(w1).Dispose();
            }
        }

        for (int i = 0; i < 1000; i += 10)
        {
            w1.DeleteDocuments(new Term("id", Convert.ToString(i / 3)));
        }

        Directory dir2 = NewDirectory();
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        IndexWriterConfig iwc1 = NewIndexWriterConfig();
        iwc1.MergePolicy = mp;
        IndexWriter w2 = new IndexWriter(dir2, iwc1);
        IndexReader reader1 = DirectoryReader.Open(w1);
        CodecReader[] codecReaders = reader1.Leaves.Stream().Map(v => v.Reader).Map((t) =>
        {
            try
            {
                return SlowCodecReaderWrapper.Wrap(t);
            }
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }
        }).ToArray();
        w2.AddIndexes(codecReaders);
        w1.ForceMerge(1);
        reader1.Dispose();
        reader1 = DirectoryReader.Open(w1);
        IndexReader reader2 = DirectoryReader.Open(w2);
        AssertEquals(1, reader2.Leaves.Count);
        AssertEquals(reader1.MaxDoc, reader2.MaxDoc);
        StoredFields storedFields1 = reader1.GetStoredFields();
        StoredFields storedFields2 = reader2.GetStoredFields();
        // Check that data is consistent
        for (int i = 0; i < reader1.MaxDoc; ++i)
        {
            Document doc1 = storedFields1.GetDocument(i);
            string id = doc1["id"];
            string body = doc1["body"];
            PostingsEnum pe = reader2.Leaves[0].Reader.GetPostings(new Term("id", id));
            AssertNotNull(pe);
            int docID2 = pe.NextDoc();
            AssertNotEquals(DocIdSetIterator.NoMoreDocs, docID2);
            AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
            Document doc2 = storedFields2.GetDocument(docID2);
            AssertEquals(id, doc2["id"]);
            AssertEquals(body, doc2["body"]);
        }

        // Check that reader2 actually got reordered. This can only happen due to BPIndexReorderer since
        // it uses a log merge-policy under the hood, which only merges adjacent segments.
        bool reordered = false;
        int previousId = -1;
        for (int i = 0; i < reader2.MaxDoc; ++i)
        {
            Document doc2 = storedFields2.GetDocument(i);
            string idString = doc2["id"];
            int id = int.Parse(idString);
            if (id < previousId)
            {
                reordered = true;
                break;
            }

            previousId = id;
        }

        AssertTrue(reordered);
        SegmentReader sr = (SegmentReader)reader2.Leaves[0].Reader;
        string reorderedString = sr.SegmentInfo.Info.Diagnostics[BPReorderingMergePolicy.Reordered];
        AssertEquals("true", reorderedString);
        IOUtils.Dispose(reader1, reader2, w1, w2, dir1, dir2);
    }

    public virtual void TestReorderDoesntHaveEnoughRAM()
    {
        // This just makes sure that reordering the index on merge does not corrupt its content
        Directory dir = NewDirectory();
        reorderer.SetRAMBudgetMB(double.Epsilon);
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = mp;
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        StringField idField = new StringField("id", "", Field.Store.Yes);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.Yes);
        doc.Add(bodyField);
        KnnFloatVectorField vectorField = new KnnFloatVectorField("vector", new float[] { 0 });
        doc.Add(vectorField);
        for (int i = 0; i < 10; ++i)
        {
            idField.SetStringValue(Convert.ToString(i));
            int intValue = i % 2 == 0 ? 0 : i % 10;
            bodyField.SetStringValue(Convert.ToString(intValue));
            vectorField.SetVectorValue(new float[] { intValue });
            w.AddDocument(doc);
            DirectoryReader.Open(w).Dispose();
        }

        w.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(w);
        StoredFields storedFields = reader.GetStoredFields();
        // This test fails if exceptions get thrown due to lack of RAM
        // We expect BP to not run, so the doc ID order should not be modified
        for (int i = 0; i < reader.MaxDoc; ++i)
        {
            Document storedDoc = storedFields.GetDocument(i);
            string id = storedDoc["id"];
            AssertEquals(Convert.ToString(i), id);
        }

        IOUtils.Dispose(reader, w, dir);
    }
}

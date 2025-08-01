using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergePolicy(mp));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField idField = new StringField("id", "", Field.Store.YES);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.YES);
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
        AssertEquals(reader1.MaxDoc(), reader2.MaxDoc());
        StoredFields storedFields1 = reader1.StoredFields();
        StoredFields storedFields2 = reader2.StoredFields();
        // Check that data is consistent
        for (int i = 0; i < reader1.MaxDoc(); ++i)
        {
            Lucene.Document.Document doc1 = storedFields1.Document(i);
            string id = doc1["id"];
            string body = doc1["body"];
            PostingsEnum pe = reader2.Leaves()[0].Reader().Postings(new Term("id", id));
            AssertNotNull(pe);
            int docID2 = pe.NextDoc();
            AssertNotEquals(DocIdSetIterator.NO_MORE_DOCS, docID2);
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, pe.NextDoc());
            Lucene.Document.Document doc2 = storedFields2.Document(docID2);
            AssertEquals(id, doc2["id"]);
            AssertEquals(body, doc2["body"]);
        }

        // Check that reader2 actually got reordered. This can only happen due to BPIndexReorderer since
        // it uses a log merge-policy under the hood, which only merges adjacent segments.
        bool reordered = false;
        int previousId = -1;
        for (int i = 0; i < reader2.MaxDoc(); ++i)
        {
            Lucene.Document.Document doc2 = storedFields2.Document(i);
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
        SegmentReader sr = (SegmentReader)(reader2.Leaves()[0].Reader());
        string reorderedString = sr.GetSegmentInfo().info.GetDiagnostics()[BPReorderingMergePolicy.REORDERED];
        AssertEquals("true", reorderedString);
        IOUtils.Dispose(reader1, reader2, w1, w2, dir1, dir2);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestReorderOnAddIndexes()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField idField = new StringField("id", "", Field.Store.YES);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.YES);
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

        Lucene.Store.Directory dir2 = NewDirectory();
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergePolicy(mp));
        IndexReader reader1 = DirectoryReader.Open(w1);
        CodecReader[] codecReaders = reader1.Leaves().Stream().Map(v=>v.Reader()).Map(((t) =>
        {
            try
            {
                return SlowCodecReaderWrapper.Wrap(t);
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(nameof(IOException), e);
            }
        })).ToArray();
        w2.AddIndexes(codecReaders);
        w1.ForceMerge(1);
        reader1.Dispose();
        reader1 = DirectoryReader.Open(w1);
        IndexReader reader2 = DirectoryReader.Open(w2);
        AssertEquals(1, reader2.Leaves().Count);
        AssertEquals(reader1.MaxDoc(), reader2.MaxDoc());
        StoredFields storedFields1 = reader1.StoredFields();
        StoredFields storedFields2 = reader2.StoredFields();
        // Check that data is consistent
        for (int i = 0; i < reader1.MaxDoc(); ++i)
        {
            Lucene.Document.Document doc1 = storedFields1.Document(i);
            string id = doc1["id"];
            string body = doc1["body"];
            PostingsEnum pe = reader2.Leaves()[0].Reader().Postings(new Term("id", id));
            AssertNotNull(pe);
            int docID2 = pe.NextDoc();
            AssertNotEquals(DocIdSetIterator.NO_MORE_DOCS, docID2);
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, pe.NextDoc());
            Lucene.Document.Document doc2 = storedFields2.Document(docID2);
            AssertEquals(id, doc2["id"]);
            AssertEquals(body, doc2["body"]);
        }

        // Check that reader2 actually got reordered. This can only happen due to BPIndexReorderer since
        // it uses a log merge-policy under the hood, which only merges adjacent segments.
        bool reordered = false;
        int previousId = -1;
        for (int i = 0; i < reader2.MaxDoc(); ++i)
        {
            Lucene.Document.Document doc2 = storedFields2.Document(i);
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
        SegmentReader sr = (SegmentReader)(reader2.Leaves()[0].Reader());
        string reorderedString = sr.GetSegmentInfo().info.GetDiagnostics()[BPReorderingMergePolicy.REORDERED];
        AssertEquals("true", reorderedString);
        IOUtils.Dispose(reader1, reader2, w1, w2, dir1, dir2);
    }

    public virtual void TestReorderDoesntHaveEnoughRAM()
    {
        // This just makes sure that reordering the index on merge does not corrupt its content
        Lucene.Store.Directory dir = NewDirectory();
        reorderer.SetRAMBudgetMB(double.MinValue);
        BPReorderingMergePolicy mp = new BPReorderingMergePolicy(NewLogMergePolicy(), reorderer);
        mp.SetMinNaturalMergeNumDocs(2);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(mp));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField idField = new StringField("id", "", Field.Store.YES);
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.YES);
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
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        StoredFields storedFields = reader.StoredFields();
        // This test fails if exceptions get thrown due to lack of RAM
        // We expect BP to not run, so the doc ID order should not be modified
        for (int i = 0; i < reader.MaxDoc(); ++i)
        {
            Lucene.Document.Document storedDoc = storedFields.Document(i);
            string id = storedDoc["id"];
            AssertEquals(Convert.ToString(i), id);
        }

        IOUtils.Dispose(reader, w, dir);
    }
}
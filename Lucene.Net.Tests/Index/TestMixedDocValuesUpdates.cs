using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestMixedDocValuesUpdates : LuceneTestCase
{
    public virtual void TestManyReopensAndFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        LogMergePolicy lmp = NewLogMergePolicy();
        // merge often
        lmp.SetMergeFactor(3);
        conf.SetMergePolicy(lmp);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        bool isNRT = random.NextBoolean();
        Org.Apache.Lucene.Index.DirectoryReader reader;
        if (isNRT)
        {
            reader = DirectoryReader.Open(writer);
        }
        else
        {
            writer.Commit();
            reader = DirectoryReader.Open(dir);
        }

        // 3-7
        int numFields = random.NextInt(4) + 3;
        // 1-3
        int numNDVFields = random.NextInt(numFields / 2) + 1;
        long[] fieldValues = new long[numFields];
        for (int i = 0; i < fieldValues.Length; i++)
        {
            fieldValues[i] = 1;
        }

        int numRounds = AtLeast(15);
        int docID = 0;
        for (int i = 0; i < numRounds; i++)
        {
            int numDocs = AtLeast(5);
            // System.out.println("TEST: round=" + i + ", numDocs=" + numDocs);
            for (int j = 0; j < numDocs; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", "doc-" + docID, Store.NO));
                // update key
                doc.Add(new StringField("key", "all", Store.NO));
                // add all fields with their current value
                for (int f = 0; f < fieldValues.Length; f++)
                {
                    if (f < numNDVFields)
                    {
                        doc.Add(new NumericDocValuesField("f" + f, fieldValues[f]));
                    }
                    else
                    {
                        doc.Add(new BinaryDocValuesField("f" + f, TestBinaryDocValuesUpdates.ToBytes(fieldValues[f])));
                    }
                }

                writer.AddDocument(doc);
                ++docID;
            }

            int fieldIdx = random.NextInt(fieldValues.Length);
            string updateField = "f" + fieldIdx;
            if (fieldIdx < numNDVFields)
            {
                writer.UpdateNumericDocValue(new Term("key", "all"), updateField, ++fieldValues[fieldIdx]);
            }
            else
            {
                writer.UpdateBinaryDocValue(new Term("key", "all"), updateField, TestBinaryDocValuesUpdates.ToBytes(++fieldValues[fieldIdx]));
            }

            if (random.NextDouble() < 0.2)
            {
                // might also delete an already deleted document, ok!
                int deleteDoc = random.NextInt(docID);
                writer.DeleteDocuments(new Term("id", "doc-" + deleteDoc)); //        System.out.println("[" + Thread.currentThread().getName() + "]: deleted document:
            // doc-" + deleteDoc);
            }

            // verify reader
            if (!isNRT)
            {
                writer.Commit();
            }

            //      System.out.println("[" + Thread.currentThread().getName() + "]: reopen reader: " +
            // reader);
            Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
            AssertNotNull(newReader);
            reader.Dispose();
            reader = newReader;
            //      System.out.println("[" + Thread.currentThread().getName() + "]: reopened reader: " +
            // reader);
            // we delete at most one document per round
            AssertTrue(reader.NumDocs() > 0);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                //        System.out.println(((SegmentReader) r).getSegmentName());
                Bits liveDocs = r.GetLiveDocs();
                for (int field = 0; field < fieldValues.Length; field++)
                {
                    string f = "f" + field;
                    BinaryDocValues bdv = r.GetBinaryDocValues(f);
                    NumericDocValues ndv = r.GetNumericDocValues(f);
                    if (field < numNDVFields)
                    {
                        AssertNotNull(ndv);
                        AssertNull(bdv);
                    }
                    else
                    {
                        AssertNull(ndv);
                        AssertNotNull(bdv);
                    }

                    int maxDoc = r.MaxDoc();
                    for (int doc = 0; doc < maxDoc; doc++)
                    {
                        if (liveDocs == null || liveDocs[doc])
                        {
                            //              System.out.println("doc=" + (doc + context.docBase) + " f='" + f + "'
                            // vslue=" + getValue(bdv, doc, scratch));
                            if (field < numNDVFields)
                            {
                                AssertEquals(doc, ndv.Advance(doc));
                                AssertEquals("invalid numeric value for doc=" + doc + ", field=" + f + ", reader=" + r, fieldValues[field], ndv.LongValue());
                            }
                            else
                            {
                                AssertEquals(doc, bdv.Advance(doc));
                                AssertEquals("invalid binary value for doc=" + doc + ", field=" + f + ", reader=" + r, fieldValues[field], TestBinaryDocValuesUpdates.GetValue(bdv));
                            }
                        }
                    }
                }
            } //      System.out.println();
        }

        writer.Dispose();
        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestStressMultiThreading()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // create index
        int numFields = TestUtil.NextInt(Random(), 2, 4);
        int numThreads = TestUtil.NextInt(Random(), 3, 6);
        int numDocs = AtLeast(2000);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "doc" + i, Store.NO));
            double group = Random().NextDouble();
            string g;
            if (group < 0.1)
                g = "g0";
            else if (group < 0.5)
                g = "g1";
            else if (group < 0.8)
                g = "g2";
            else
                g = "g3";
            doc.Add(new StringField("updKey", g, Store.NO));
            for (int j = 0; j < numFields; j++)
            {
                long value = Random().NextInt();
                doc.Add(new BinaryDocValuesField("f" + j, TestBinaryDocValuesUpdates.ToBytes(value)));
                // control, always updated to f * 2
                doc.Add(new NumericDocValuesField("cf" + j, value * 2));
            }

            writer.AddDocument(doc);
        }

        CountDownLatch done = new CountDownLatch(numThreads);
        AtomicInt32 numUpdates = new AtomicInt32(AtLeast(100));
        // same thread updates a field as well as reopens
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper("UpdateThread-" + i, numUpdates, numFields, writer, numDocs, done);
        }

        foreach (ThreadWrapper t in threads)
            t.Start();
        done.Await();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            LeafReader r = context.Reader();
            for (int i = 0; i < numFields; i++)
            {
                BinaryDocValues bdv = r.GetBinaryDocValues("f" + i);
                NumericDocValues control = r.GetNumericDocValues("cf" + i);
                Bits liveDocs = r.GetLiveDocs();
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    if (liveDocs == null || liveDocs[j])
                    {
                        AssertEquals(j, control.Advance(j));
                        long ctrlValue = control.LongValue();
                        AssertEquals(j, bdv.Advance(j));
                        long bdvValue = TestBinaryDocValuesUpdates.GetValue(bdv) * 2;
                        //              if (ctrlValue != bdvValue) {
                        //                System.out.println("seg=" + r + ", f=f" + i + ", doc=" + j + ",
                        // group=" + r.storedFields().document(j).get("updKey") + ", ctrlValue=" + ctrlValue +
                        // ", bdvBytes=" +
                        // scratch);
                        //              }
                        AssertEquals(ctrlValue, bdvValue);
                    }
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            Org.Apache.Lucene.Index.DirectoryReader reader = null;
            bool success = false;
            try
            {
                Random random = Random();
                while (numUpdates.GetAndDecrement() > 0)
                {
                    double group = random.NextDouble();
                    Term t;
                    if (group < 0.1)
                        t = new Term("updKey", "g0");
                    else if (group < 0.5)
                        t = new Term("updKey", "g1");
                    else if (group < 0.8)
                        t = new Term("updKey", "g2");
                    else
                        t = new Term("updKey", "g3");
                    //              System.out.println("[" + Thread.currentThread().getName() + "]
                    // numUpdates=" + numUpdates + " updateTerm=" + t);
                    int field = Random().NextInt(numFields);
                    string f = "f" + field;
                    string cf = "cf" + field;
                    long updValue = random.NextInt();
                    //              System.err.println("[" + Thread.currentThread().getName() + "] t="
                    // + t + ", f=" + f + ", updValue=" + updValue);
                    writer.UpdateDocValues(t, new BinaryDocValuesField(f, TestBinaryDocValuesUpdates.ToBytes(updValue)), new NumericDocValuesField(cf, updValue * 2));
                    if (random.NextDouble() < 0.2)
                    {
                        // delete a random document
                        int doc = random.NextInt(numDocs);
                        //                System.out.println("[" + Thread.currentThread().getName() + "]
                        // deleteDoc=doc" + doc);
                        writer.DeleteDocuments(new Term("id", "doc" + doc));
                    }

                    if (random.NextDouble() < 0.05)
                    {
                        // commit every 20 updates on average
                        //                  System.out.println("[" + Thread.currentThread().getName() +
                        // "] commit");
                        writer.Commit();
                    }

                    if (random.NextDouble() < 0.1)
                    {
                        // reopen NRT reader (apply updates), on average once every 10
                        // updates
                        if (reader == null)
                        {
                            //                  System.out.println("[" + Thread.currentThread().getName()
                            // + "] open NRT");
                            reader = DirectoryReader.Open(writer);
                        }
                        else
                        {
                            //                  System.out.println("[" + Thread.currentThread().getName()
                            // + "] reopen NRT");
                            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(reader, writer);
                            if (r2 != null)
                            {
                                reader.Dispose();
                                reader = r2;
                            }
                        }
                    }
                }

                //            System.out.println("[" + Thread.currentThread().getName() + "] DONE");
                success = true;
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
            finally
            {
                if (reader != null)
                {
                    try
                    {
                        reader.Dispose();
                    }
                    catch (System.IO.IOException e)
                    {
                        if (success)
                        {
                            // suppress this exception only if there was another exception
                            throw new Exception(e);
                        }
                    }
                }

                done.CountDown();
            }
        }

        private readonly object arg1;
        private readonly AtomicInt32 numUpdates;
        private readonly // create index
        int numFields;
        private readonly Org.Apache.Lucene.Index.IndexWriter writer;
        private readonly int numDocs;
        private readonly CountDownLatch done;
        public AnonymousThreadWrapper(object arg1, AtomicInt32 numUpdates, // create index
        int numFields, Org.Apache.Lucene.Index.IndexWriter writer, int numDocs, CountDownLatch done) : base(arg1)
        {
            this.numUpdates = numUpdates;
            this.numFields = numFields;
            this.writer = writer;
            this.numDocs = numDocs;
            this.done = done;
        }
    }

    public virtual void TestUpdateDifferentDocsInDifferentGens()
    {
        // update same document multiple times across generations
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxBufferedDocs(4);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(10);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "doc" + i, Store.NO));
            long value = Random().NextInt();
            doc.Add(new BinaryDocValuesField("f", TestBinaryDocValuesUpdates.ToBytes(value)));
            doc.Add(new NumericDocValuesField("cf", value * 2));
            writer.AddDocument(doc);
        }

        int numGens = AtLeast(5);
        for (int i = 0; i < numGens; i++)
        {
            int doc = Random().NextInt(numDocs);
            Term t = new Term("id", "doc" + doc);
            long value = Random().NextLong();
            if (Random().NextBoolean())
            {
                DoUpdate(t, writer, new BinaryDocValuesField("f", TestBinaryDocValuesUpdates.ToBytes(value)), new NumericDocValuesField("cf", value * 2));
            }
            else
            {
                writer.UpdateDocValues(t, new BinaryDocValuesField("f", TestBinaryDocValuesUpdates.ToBytes(value)), new NumericDocValuesField("cf", value * 2));
            }

            Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                LeafReader r = context.Reader();
                BinaryDocValues fbdv = r.GetBinaryDocValues("f");
                NumericDocValues cfndv = r.GetNumericDocValues("cf");
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, cfndv.NextDoc());
                    AssertEquals(j, fbdv.NextDoc());
                    AssertEquals(cfndv.LongValue(), TestBinaryDocValuesUpdates.GetValue(fbdv) * 2);
                }
            }

            reader.Dispose();
        }

        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestTonsOfUpdates()
    {
        // LUCENE-5248: make sure that when there are many updates, we don't use too much RAM
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Random random = Random();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(random));
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        // don't flush by doc
        conf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        // test data: lots of documents (few 10Ks) and lots of update terms (few hundreds)
        int numDocs = AtLeast(20000);
        int numBinaryFields = AtLeast(5);
        // terms should affect many docs
        int numTerms = TestUtil.NextInt(random, 10, 100);
        HashSet<string> updateTerms = new HashSet();
        while (updateTerms.Count < numTerms)
        {
            updateTerms.Add(TestUtil.RandomSimpleString(random));
        }

        //    System.out.println("numDocs=" + numDocs + " numBinaryFields=" + numBinaryFields + "
        // numTerms=" + numTerms);
        // build a large index with many BDV fields and update terms
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numUpdateTerms = TestUtil.NextInt(random, 1, numTerms / 10);
            for (int j = 0; j < numUpdateTerms; j++)
            {
                doc.Add(new StringField("upd", RandomPicks.RandomFrom(random, updateTerms), Store.NO));
            }

            for (int j = 0; j < numBinaryFields; j++)
            {
                long val = random.NextInt();
                doc.Add(new BinaryDocValuesField("f" + j, TestBinaryDocValuesUpdates.ToBytes(val)));
                doc.Add(new NumericDocValuesField("cf" + j, val * 2));
            }

            writer.AddDocument(doc);
        }

        // commit so there's something to apply to
        writer.Commit();
        // set to flush every 2048 bytes (approximately every 12 updates), so we get
        // many flushes during binary updates
        writer.GetConfig().SetRAMBufferSizeMB(2048.0 / 1024 / 1024);
        int numUpdates = AtLeast(100);
        //    System.out.println("numUpdates=" + numUpdates);
        for (int i = 0; i < numUpdates; i++)
        {
            int field = random.NextInt(numBinaryFields);
            Term updateTerm = new Term("upd", RandomPicks.RandomFrom(random, updateTerms));
            long value = random.NextInt();
            writer.UpdateDocValues(updateTerm, new BinaryDocValuesField("f" + field, TestBinaryDocValuesUpdates.ToBytes(value)), new NumericDocValuesField("cf" + field, value * 2));
        }

        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        foreach (LeafReaderContext context in reader.Leaves())
        {
            for (int i = 0; i < numBinaryFields; i++)
            {
                LeafReader r = context.Reader();
                BinaryDocValues f = r.GetBinaryDocValues("f" + i);
                NumericDocValues cf = r.GetNumericDocValues("cf" + i);
                for (int j = 0; j < r.MaxDoc(); j++)
                {
                    AssertEquals(j, cf.NextDoc());
                    AssertEquals(j, f.NextDoc());
                    AssertEquals("reader=" + r + ", field=f" + i + ", doc=" + j, cf.LongValue(), TestBinaryDocValuesUpdates.GetValue(f) * 2);
                }
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestTryUpdateDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = 1 + Random().NextInt(128);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "" + i, Store.YES));
            doc.Add(new NumericDocValuesField("numericId", i));
            doc.Add(new BinaryDocValuesField("binaryId", new BytesRef(new byte[] { (byte)(i) })));
            writer.AddDocument(doc);
            if (Random().NextBoolean())
            {
                writer.Flush();
            }
        }

        int doc = Random().NextInt(numDocs);
        DoUpdate(new Term("id", "" + doc), writer, new NumericDocValuesField("numericId", doc + 1), new BinaryDocValuesField("binaryId", new BytesRef(new byte[] { (byte)((doc + 1)) })));
        IndexReader reader = DirectoryReader.Open(writer);
        NumericDocValues numericIdValues = null;
        BinaryDocValues binaryIdValues = null;
        foreach (LeafReaderContext c in reader.Leaves())
        {
            TopDocs topDocs = new IndexSearcher(c.Reader()).Search(new TermQuery(new Term("id", "" + doc)), 10);
            if (topDocs.totalHits.Value() == 1)
            {
                AssertNull(numericIdValues);
                AssertNull(binaryIdValues);
                numericIdValues = c.Reader().GetNumericDocValues("numericId");
                AssertEquals(topDocs.scoreDocs[0].doc, numericIdValues.Advance(topDocs.scoreDocs[0].doc));
                binaryIdValues = c.Reader().GetBinaryDocValues("binaryId");
                AssertEquals(topDocs.scoreDocs[0].doc, binaryIdValues.Advance(topDocs.scoreDocs[0].doc));
            }
            else
            {
                AssertEquals(0, topDocs.totalHits.Value());
            }
        }

        AssertNotNull(numericIdValues);
        AssertNotNull(binaryIdValues);
        AssertEquals(doc + 1, numericIdValues.LongValue());
        AssertEquals(new BytesRef(new byte[] { (byte)((doc + 1)) }), binaryIdValues.BinaryValue());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestTryUpdateMultiThreaded()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        ReentrantLock[] locks = new ReentrantLock[25 + Random().NextInt(50)];
        long[] values = new long[locks.Length];
        for (int i = 0; i < locks.Length; i++)
        {
            locks[i] = new ReentrantLock();
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            values[i] = Random().NextLong();
            doc.Add(new StringField("id", Convert.ToString(i), Store.NO));
            doc.Add(new NumericDocValuesField("value", values[i]));
            writer.AddDocument(doc);
        }

        int numThreads = TEST_NIGHTLY ? 2 + Random().NextInt(3) : 2;
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CyclicBarrier barrier = new CyclicBarrier(threads.Length + 1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                try
                {
                    barrier.Await();
                    for (int doc = 0; doc < 1000; doc++)
                    {
                        int docId = Random().NextInt(locks.length);
                        locks[docId].Lock();
                        try
                        {
                            // sometimes reset it
                            long value = Rarely() ? null : Random().NextLong();
                            if (Random().NextBoolean())
                            {
                                writer.UpdateDocValues(new Term("id", docId + ""), new NumericDocValuesField("value", value));
                            }
                            else
                            {
                                DoUpdate(new Term("id", docId + ""), writer, new NumericDocValuesField("value", value));
                            }

                            values[docId] = value;
                        }
                        catch (System.IO.IOException e)
                        {
                            throw new InvalidOperationException(e);
                        }
                        finally
                        {
                            locks[docId].Unlock();
                        }

                        if (Rarely())
                        {
                            writer.Flush();
                        }
                    }
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            threads[i].Start();
        }

        barrier.Await();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            for (int i = 0; i < locks.Length; i++)
            {
                locks[i].Lock();
                try
                {
                    long value = values[i];
                    TopDocs topDocs = new IndexSearcher(reader).Search(new TermQuery(new Term("id", "" + i)), 10);
                    AssertEquals(topDocs.totalHits.Value(), 1);
                    int docID = topDocs.scoreDocs[0].doc;
                    IList<LeafReaderContext> leaves = reader.Leaves();
                    int subIndex = ReaderUtil.SubIndex(docID, leaves);
                    LeafReader leafReader = leaves[subIndex].Reader();
                    docID -= leaves[subIndex].docBase;
                    NumericDocValues numericDocValues = leafReader.GetNumericDocValues("value");
                    if (value == null)
                    {
                        AssertFalse("docID: " + docID, numericDocValues.AdvanceExact(docID));
                    }
                    else
                    {
                        AssertTrue("docID: " + docID, numericDocValues.AdvanceExact(docID));
                        AssertEquals(numericDocValues.LongValue(), value.LongValue());
                    }
                }
                finally
                {
                    locks[i].Unlock();
                }
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    internal static void DoUpdate(Term doc, Org.Apache.Lucene.Index.IndexWriter writer, params Org.Apache.Lucene.Document.Field[] fields)
    {
        long seqId = -1;
        do
        {
            // retry if we just committing a merge
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(reader).Search(new TermQuery(doc), 10);
                AssertEquals(1, topDocs.totalHits.Value());
                int theDoc = topDocs.scoreDocs[0].doc;
                seqId = writer.TryUpdateDocValue(reader, theDoc, fields);
            }
        }
        while (seqId == -1);
    }

    public virtual void TestResetValue()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Store.NO));
        doc.Add(new NumericDocValuesField("val", 5));
        doc.Add(new BinaryDocValuesField("val-bin", new BytesRef(new byte[] { (byte)(5) })));
        writer.AddDocument(doc);
        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count);
            LeafReader r = reader.Leaves()[0].Reader();
            NumericDocValues ndv = r.GetNumericDocValues("val");
            AssertEquals(0, ndv.NextDoc());
            AssertEquals(5, ndv.LongValue());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ndv.NextDoc());
            BinaryDocValues bdv = r.GetBinaryDocValues("val-bin");
            AssertEquals(0, bdv.NextDoc());
            AssertEquals(new BytesRef(new byte[] { (byte)(5) }), bdv.BinaryValue());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bdv.NextDoc());
        }

        writer.UpdateDocValues(new Term("id", "0"), new BinaryDocValuesField("val-bin", null));
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count);
            LeafReader r = reader.Leaves()[0].Reader();
            NumericDocValues ndv = r.GetNumericDocValues("val");
            AssertEquals(0, ndv.NextDoc());
            AssertEquals(5, ndv.LongValue());
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ndv.NextDoc());
            BinaryDocValues bdv = r.GetBinaryDocValues("val-bin");
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bdv.NextDoc());
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestResetValueMultipleDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numDocs = 10 + Random().NextInt(50);
        int currentSeqId = 0;
        int[] seqId = new int[]
        {
            -1,
            -1,
            -1,
            -1,
            -1
        };
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int id = Random().NextInt(5);
            seqId[id] = currentSeqId;
            doc.Add(new StringField("id", "" + id, Store.YES));
            doc.Add(new NumericDocValuesField("seqID", currentSeqId++));
            doc.Add(new NumericDocValuesField("is_live", 1));
            if (i > 0)
            {
                writer.UpdateDocValues(new Term("id", "" + id), new NumericDocValuesField("is_live", null));
            }

            writer.AddDocument(doc);
            if (Random().NextBoolean())
            {
                writer.Flush();
            }
        }

        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        // check if every doc has been selected at least once
        int numHits = 0;
        foreach (int i in seqId)
        {
            if (i > -1)
            {
                numHits++;
            }
        }

        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            TopDocs is_live = searcher.Search(new FieldExistsQuery("is_live"), 5);
            AssertEquals(numHits, is_live.totalHits.Value());
            StoredFields storedFields = reader.StoredFields();
            foreach (ScoreDoc doc in is_live.scoreDocs)
            {
                int id = int.Parse(storedFields.Document(doc.doc)["id"]);
                int i = ReaderUtil.SubIndex(doc.doc, reader.Leaves());
                AssertTrue(i >= 0);
                LeafReaderContext leafReaderContext = reader.Leaves()[i];
                NumericDocValues seqID = leafReaderContext.Reader().GetNumericDocValues("seqID");
                AssertNotNull(seqID);
                AssertTrue(seqID.AdvanceExact(doc.doc - leafReaderContext.docBase));
                AssertEquals(seqId[id], seqID.LongValue());
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestUpdateNotExistingFieldDV()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Store.YES));
            doc.Add(new NumericDocValuesField("test", 1));
            writer.AddDocument(doc);
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("not_existing", 1));
            Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
            doc1.Add(new StringField("id", "2", Store.YES));
            doc1.Add(new BinaryDocValuesField("not_existing", new BytesRef()));
            ArgumentException iae = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(doc1)));
            AssertEquals("cannot change field \"not_existing\" from doc values type=NUMERIC to inconsistent doc values type=BINARY", iae.GetMessage());
            iae = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateDocValues(new Term("id", "1"), new BinaryDocValuesField("not_existing", new BytesRef()))));
            AssertEquals("Can't update [BINARY] doc values; the field [not_existing] has inconsistent doc values' type of [NUMERIC].", iae.GetMessage());
        }
    }

    public virtual void TestUpdateFieldWithNoPreviousDocValuesThrowsError()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Store.YES));
            writer.AddDocument(doc);
            if (Random().NextBoolean())
            {
                using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    NumericDocValues id = reader.Leaves()[0].Reader().GetNumericDocValues("id");
                    AssertNull(id);
                }
            }
            else if (Random().NextBoolean())
            {
                writer.Commit();
            }

            ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("id", 1))));
            AssertEquals("Can't update [NUMERIC] doc values; the field [id] has inconsistent doc values' type of [NONE].", exception.GetMessage());
        }
    }
}
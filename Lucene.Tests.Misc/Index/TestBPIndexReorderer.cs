using static Lucene.Misc.Index.BPIndexReorderer;
using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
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
public class TestBPIndexReorderer : LuceneTestCase
{
    public virtual void TestSingleTerm()
    {
        DoTestSingleTerm(null);
    }

    public virtual void TestSingleTermWithForkJoinPool()
    {
        int concurrency = TestUtil.NextInt(Random(), 1, 8);
        // The default ForkJoinPool implementation uses a thread factory that removes all permissions on
        // threads, so we need to create our own to avoid tests failing with FS-based directories.
        ForkJoinPool pool = new ForkJoinPool(concurrency, ((p) => new ForkJoinWorkerThread(p)), null, Random().NextBoolean());
        try
        {
            DoTestSingleTerm(pool);
        }
        finally
        {
            pool.Shutdown();
        }
    }

    public virtual void DoTestSingleTerm(ForkJoinPool pool)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StoredField idField = new StoredField("id", "");
        doc.Add(idField);
        StringField bodyField = new StringField("body", "", Field.Store.NO);
        doc.Add(bodyField);
        idField.SetStringValue("1");
        bodyField.SetStringValue("lucene");
        w.AddDocument(doc);
        idField.SetStringValue("2");
        bodyField.SetStringValue("lucene");
        w.AddDocument(doc);
        idField.SetStringValue("3");
        bodyField.SetStringValue("search");
        w.AddDocument(doc);
        idField.SetStringValue("4");
        bodyField.SetStringValue("lucene");
        w.AddDocument(doc);
        idField.SetStringValue("5");
        bodyField.SetStringValue("search");
        w.AddDocument(doc);
        idField.SetStringValue("6");
        bodyField.SetStringValue("lucene");
        w.AddDocument(doc);
        idField.SetStringValue("7");
        bodyField.SetStringValue("search");
        w.AddDocument(doc);
        idField.SetStringValue("8");
        bodyField.SetStringValue("search");
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        LeafReader leafRealer = GetOnlyLeafReader(reader);
        CodecReader codecReader = SlowCodecReaderWrapper.Wrap(leafRealer);
        BPIndexReorderer reorderer = new BPIndexReorderer();
        reorderer.SetMinDocFreq(2);
        reorderer.SetMinPartitionSize(1);
        reorderer.SetMaxIters(10);
        CodecReader reordered = reorderer.Reorder(codecReader, dir, pool);
        string[] ids = new string[codecReader.MaxDoc()];
        StoredFields storedFields = reordered.StoredFields();
        for (int i = 0; i < codecReader.MaxDoc(); ++i)
        {
            ids[i] = storedFields.Document(i)["id"];
        }

        AssertArrayEquals(new string[] { "1", "2", "4", "6", "3", "5", "7", "8" }, ids);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleTermWithBlocks()
    {
        DoTestSingleTermWithBlocks(null);
    }

    public virtual void TestSingleTermWithBlocksAndForkJoinPool()
    {
        int concurrency = TestUtil.NextInt(Random(), 1, 8);
        // The default ForkJoinPool implementation uses a thread factory that removes all permissions on
        // threads, so we need to create our own to avoid tests failing with FS-based directories.
        ForkJoinPool pool = new ForkJoinPool(concurrency, ((p) => new ForkJoinWorkerThread(p)), null, Random().NextBoolean());
        try
        {
            DoTestSingleTermWithBlocks(pool);
        }
        finally
        {
            pool.Shutdown();
        }
    }

    private void DoTestSingleTermWithBlocks(ForkJoinPool pool)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetParentField("parent").SetMergePolicy(NewLogMergePolicy()));
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        // 0-2
        w.AddDocuments(CreateBlock("1", "lucene", "search", "lucene"));
        // 3
        w.AddDocuments(CreateBlock("2", "lucene"));
        // 4-6
        w.AddDocuments(CreateBlock("3", "search", "lucene", "search"));
        // 7-9
        w.AddDocuments(CreateBlock("4", "lucene", "lucene", "search"));
        // 10-13
        w.AddDocuments(CreateBlock("5", "lucene", "lucene", "lucene", "lucene"));
        // 14-16
        w.AddDocuments(CreateBlock("6", "search", "search", "search"));
        // 17-19
        w.AddDocuments(CreateBlock("7", "search", "lucene", "search"));
        // 20-21
        w.AddDocuments(CreateBlock("8", "search", "search"));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        LeafReader leafRealer = GetOnlyLeafReader(reader);
        CodecReader codecReader = SlowCodecReaderWrapper.Wrap(leafRealer);
        BPIndexReorderer reorderer = new BPIndexReorderer();
        reorderer.SetMinDocFreq(2);
        reorderer.SetMinPartitionSize(1);
        reorderer.SetMaxIters(10);
        CodecReader reordered = reorderer.Reorder(codecReader, dir, pool);
        StoredFields storedFields = reordered.StoredFields();
        AssertEquals("2", storedFields.Document(0)["id"]);
        AssertEquals("1", storedFields.Document(1)["parent_id"]);
        AssertEquals("0", storedFields.Document(1)["child_id"]);
        AssertEquals("1", storedFields.Document(2)["parent_id"]);
        AssertEquals("1", storedFields.Document(2)["child_id"]);
        AssertEquals("1", storedFields.Document(3)["id"]);
        AssertEquals("4", storedFields.Document(4)["parent_id"]);
        AssertEquals("0", storedFields.Document(4)["child_id"]);
        AssertEquals("4", storedFields.Document(5)["parent_id"]);
        AssertEquals("1", storedFields.Document(5)["child_id"]);
        AssertEquals("4", storedFields.Document(6)["id"]);
        AssertEquals("5", storedFields.Document(7)["parent_id"]);
        AssertEquals("0", storedFields.Document(7)["child_id"]);
        AssertEquals("5", storedFields.Document(8)["parent_id"]);
        AssertEquals("1", storedFields.Document(8)["child_id"]);
        AssertEquals("5", storedFields.Document(9)["parent_id"]);
        AssertEquals("2", storedFields.Document(9)["child_id"]);
        AssertEquals("5", storedFields.Document(10)["id"]);
        AssertEquals("3", storedFields.Document(11)["parent_id"]);
        AssertEquals("0", storedFields.Document(11)["child_id"]);
        AssertEquals("3", storedFields.Document(12)["parent_id"]);
        AssertEquals("1", storedFields.Document(12)["child_id"]);
        AssertEquals("3", storedFields.Document(13)["id"]);
        AssertEquals("7", storedFields.Document(14)["parent_id"]);
        AssertEquals("0", storedFields.Document(14)["child_id"]);
        AssertEquals("7", storedFields.Document(15)["parent_id"]);
        AssertEquals("1", storedFields.Document(15)["child_id"]);
        AssertEquals("7", storedFields.Document(16)["id"]);
        AssertEquals("8", storedFields.Document(17)["parent_id"]);
        AssertEquals("0", storedFields.Document(17)["child_id"]);
        AssertEquals("8", storedFields.Document(18)["id"]);
        AssertEquals("6", storedFields.Document(19)["parent_id"]);
        AssertEquals("0", storedFields.Document(19)["child_id"]);
        AssertEquals("6", storedFields.Document(20)["parent_id"]);
        AssertEquals("1", storedFields.Document(20)["child_id"]);
        AssertEquals("6", storedFields.Document(21)["id"]);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private IList<Lucene.Document.Document> CreateBlock(string parentID, params string[] values)
    {
        IList<Lucene.Document.Document> docs = new List<Lucene.Document.Document>();
        for (int i = 0; i < values.Length - 1; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StoredField("parent_id", parentID));
            doc.Add(new StoredField("child_id", Convert.ToString(i)));
            doc.Add(new StringField("body", values[i], Field.Store.NO));
            docs.Add(doc);
        }

        Lucene.Document.Document parentDoc = new Lucene.Document.Document();
        parentDoc.Add(new StoredField("id", parentID));
        parentDoc.Add(new StringField("body", values[values.Length - 1], Field.Store.NO));
        docs.Add(parentDoc);
        return docs;
    }

    public virtual void TestMultiTerm()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StoredField idField = new StoredField("id", "");
        doc.Add(idField);
        TextField bodyField = new TextField("body", "", Field.Store.NO);
        doc.Add(bodyField);
        idField.SetStringValue("1");
        bodyField.SetStringValue("apache lucene");
        w.AddDocument(doc);
        idField.SetStringValue("2");
        bodyField.SetStringValue("lucene");
        w.AddDocument(doc);
        idField.SetStringValue("3");
        bodyField.SetStringValue("apache tomcat");
        w.AddDocument(doc);
        idField.SetStringValue("4");
        bodyField.SetStringValue("apache lucene");
        w.AddDocument(doc);
        idField.SetStringValue("5");
        bodyField.SetStringValue("tomcat");
        w.AddDocument(doc);
        idField.SetStringValue("6");
        bodyField.SetStringValue("apache lucene");
        w.AddDocument(doc);
        idField.SetStringValue("7");
        bodyField.SetStringValue("tomcat");
        w.AddDocument(doc);
        idField.SetStringValue("8");
        bodyField.SetStringValue("apache tomcat");
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        LeafReader leafRealer = GetOnlyLeafReader(reader);
        CodecReader codecReader = SlowCodecReaderWrapper.Wrap(leafRealer);
        BPIndexReorderer reorderer = new BPIndexReorderer();
        reorderer.SetMinDocFreq(2);
        reorderer.SetMinPartitionSize(1);
        reorderer.SetMaxIters(10);
        CodecReader reordered = reorderer.Reorder(codecReader, dir, null);
        string[] ids = new string[codecReader.MaxDoc()];
        StoredFields storedFields = reordered.StoredFields();
        for (int i = 0; i < codecReader.MaxDoc(); ++i)
        {
            ids[i] = storedFields.Document(i)["id"];
        }

        AssertArrayEquals(new string[] { "1", "2", "4", "6", "3", "5", "7", "8" }, ids);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFastLog2()
    {
        // Test powers of 2
        for (int i = 0; i < 31; ++i)
        {
            AssertEquals(i, FastLog2(1 << i), 0F);
        }

        // Test non powers of 2
        for (int i = 3; i < 100000; ++i)
        {
            AssertEquals("" + i, (float)((Math.Log(i) / Math.Log(2))), FastLog2(i), 0.01F);
        }
    }

    public virtual void TestReadWriteInts()
    {
        int[] ints = new int[17];
        for (int len = 1; len <= 17; ++len)
        {
            // random
            for (int i = 0; i < len; ++i)
            {
                ints[i] = Random().NextInt(int.MaxValue);
            }

            DummyArrays.Sort(ints, 0, len);
            DoTestReadWriteInts(ints, len);
            // incremental
            for (int i = 0; i < len; ++i)
            {
                ints[i] = i;
            }

            DoTestReadWriteInts(ints, len);
            // incremental with offset
            for (int i = 0; i < len; ++i)
            {
                ints[i] = 100000 + i;
            }

            DoTestReadWriteInts(ints, len);
            // irregular deltas
            for (int i = 0; i < len; ++i)
            {
                ints[i] = 100000 + (i * 31) & 0x07;
            }

            DoTestReadWriteInts(ints, len);
        }
    }

    private void DoTestReadWriteInts(int[] ints, int len)
    {
        byte[] outBytes = new byte[len * sizeof(int) + 1];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(outBytes);
        BPIndexReorderer.WriteMonotonicInts(ArrayUtil.CopyOfSubArray(ints, 0, len), len, @out);
        ByteArrayDataInput @in = new ByteArrayDataInput(outBytes, 0, @out.GetPosition());
        int[] restored = new int[17];
        int restoredLen = BPIndexReorderer.ReadMonotonicInts(@in, restored);
        AssertArrayEquals(ArrayUtil.CopyOfSubArray(ints, 0, len), ArrayUtil.CopyOfSubArray(restored, 0, restoredLen));
    }

    public virtual void TestForwardIndexSorter()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            for (int bits = 2; bits < 32; bits++)
            {
                int maxDoc = (1 << bits) - 1;
                int termNum = AtLeast(100);
                IList<Entry> entryList = new List<Entry>();
                string fileName;
                using (Lucene.Store.IndexOutput @out = directory.CreateTempOutput("testForwardIndexSorter", "sort", IOContext.DEFAULT))
                {
                    for (int termId = 0; termId < termNum; termId++)
                    {
                        int docNum = 0;
                        int doc = 0;
                        while (docNum < 100 && doc < maxDoc - 1)
                        {
                            doc = Random().NextInt(doc + 1, maxDoc);
                            AssertTrue(doc >= 0);
                            docNum++;
                            entryList.Add(new Entry(doc, termId));
                            @out.WriteLong((((long)(ulong)(uint)(termId)) << 32) | (long)(ulong)(uint)(doc));
                        }
                    }

                    CodecUtil.WriteFooter(@out);
                    fileName = @out.GetName();
                }

                Collections.Sort(entryList);
                new BPIndexReorderer.ForwardIndexSorter(directory).SortAndConsume(fileName, maxDoc, new AnonymousLongConsumer(entryList));
            }
        }
    }

    internal class Entry : IComparable<Entry>
    {
        internal readonly int docId;
        internal readonly int termId;
        internal Entry(int docId, int termId)
        {
            this.docId = docId;
            this.termId = termId;
        }

        public virtual int CompareTo(Entry o)
        {
            if (docId == o.docId)
            {
                return termId.CompareTo(o.termId);
            }
            else
            {
                return docId.CompareTo(o.docId);
            }
        }
    }

    private sealed class AnonymousLongConsumer : BPIndexReorderer.LongConsumer
    {
        internal int total = 0;
        private IList<Entry> entryList;

        public AnonymousLongConsumer(IList<Entry> entryList)
        {
            this.entryList = entryList;
        }

        public void Accept(long value)
        {
            int doc = (int)(value);
            int term = (int)((value >>> 32));
            Entry entry = entryList[total];
            AssertEquals(entry.docId, doc);
            AssertEquals(entry.termId, term);
            total++;
        }

        public void OnFinish()
        {
            AssertEquals(entryList.Count, total);
        }
    }
}
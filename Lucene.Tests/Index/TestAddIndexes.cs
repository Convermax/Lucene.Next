using Lucene.Codecs;
using Lucene.Codecs.Memory;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestAddIndexes : LuceneTestCase
{
    public TestAddIndexes(ITestOutputHelper helper) : base(helper)
    {
    }

    public virtual void TestSimpleCase()
    {
        // main directory
        Directory dir = NewDirectory();
        // two auxiliary directories
        Directory aux = NewDirectory();
        Directory aux2 = NewDirectory();
        IndexWriter writer = null;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        writer = NewWriter(dir, iwc);
        // add 100 documents
        AddDocs(writer, 100);
        AssertEquals(100, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        iwc1.MergePolicy = NewLogMergePolicy();
        writer = NewWriter(aux, iwc1);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        // add 40 documents in separate files
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Create;
        writer = NewWriter(aux2, iwc2);
        // add 50 documents in compound files
        AddDocs2(writer, 50);
        AssertEquals(50, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        // test doc count before segments are merged
        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc3.OpenMode = OpenMode.Append;
        writer = NewWriter(dir, iwc3);
        AssertEquals(100, writer.GetDocStats().MaxDoc);
        writer.AddIndexes(aux, aux2);
        AssertEquals(190, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        // make sure the old index is correct
        VerifyNumDocs(aux, 40);
        // make sure the new index is correct
        VerifyNumDocs(dir, 190);
        // now add another set in.
        Directory aux3 = NewDirectory();
        writer = NewWriter(aux3, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 40 documents
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        // test doc count before segments are merged
        IndexWriterConfig iwc4 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc4.OpenMode = OpenMode.Append;
        writer = NewWriter(dir, iwc4);
        AssertEquals(190, writer.GetDocStats().MaxDoc);
        writer.AddIndexes(aux3);
        AssertEquals(230, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        // make sure the new index is correct
        VerifyNumDocs(dir, 230);
        VerifyTermDocs(dir, new Term("content", "aaa"), 180);
        VerifyTermDocs(dir, new Term("content", "bbb"), 50);
        // now fully merge it.
        IndexWriterConfig iwc5 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc5.OpenMode = OpenMode.Append;
        writer = NewWriter(dir, iwc5);
        writer.ForceMerge(1);
        writer.Dispose();
        // make sure the new index is correct
        VerifyNumDocs(dir, 230);
        VerifyTermDocs(dir, new Term("content", "aaa"), 180);
        VerifyTermDocs(dir, new Term("content", "bbb"), 50);
        // now add a single document
        Directory aux4 = NewDirectory();
        writer = NewWriter(aux4, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AddDocs2(writer, 1);
        writer.Dispose();
        IndexWriterConfig iwc6 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc6.OpenMode = OpenMode.Append;
        writer = NewWriter(dir, iwc6);
        AssertEquals(230, writer.GetDocStats().MaxDoc);
        writer.AddIndexes(aux4);
        AssertEquals(231, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        VerifyNumDocs(dir, 231);
        VerifyTermDocs(dir, new Term("content", "bbb"), 51);
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
        aux3.Dispose();
        aux4.Dispose();
    }

    public virtual void TestWithPendingDeletes()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        IndexWriter writer = NewWriter(dir, iwc);
        writer.AddIndexes(aux);
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.No));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.No));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    public virtual void TestWithPendingDeletes2()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        IndexWriter writer = NewWriter(dir, iwc);
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.No));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.No));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        writer.AddIndexes(aux);
        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    public virtual void TestWithPendingDeletes3()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        IndexWriter writer = NewWriter(dir, iwc);
        // Adds 10 docs, then replaces them with another 10
        // docs, so 10 pending deletes:
        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + (i % 10), Field.Store.No));
            doc.Add(NewTextField("content", "bbb " + i, Field.Store.No));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.UpdateDocument(new Term("id", "" + (i % 10)), doc);
        }

        // Deletes one of the 10 added docs, leaving 9:
        PhraseQuery q = new PhraseQuery("content", "bbb", "14");
        writer.DeleteDocuments(q);
        writer.AddIndexes(aux);
        writer.ForceMerge(1);
        writer.Commit();
        VerifyNumDocs(dir, 1039);
        VerifyTermDocs(dir, new Term("content", "aaa"), 1030);
        VerifyTermDocs(dir, new Term("content", "bbb"), 9);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    // case 0: add self or exceed maxMergeDocs, expect exception
    public virtual void TestAddSelf()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        IndexWriter writer = null;
        writer = NewWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents
        AddDocs(writer, 100);
        AssertEquals(100, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.MaxBufferedDocs = 1000;
        iwc.MergePolicy = NewLogMergePolicy();
        writer = NewWriter(aux, iwc);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        // add 140 documents in separate files
        AddDocs(writer, 40);
        writer.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        iwc1.MaxBufferedDocs = 1000;
        iwc1.MergePolicy = NewLogMergePolicy();
        writer = NewWriter(aux, iwc1);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        AddDocs(writer, 100);
        writer.Dispose();
        // cannot add self
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Append;
        IndexWriter writer2 = NewWriter(dir, iwc2);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            writer2.AddIndexes(aux, dir);
        });
        AssertEquals(100, writer2.GetDocStats().MaxDoc);
        writer2.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 100);
        dir.Dispose();
        aux.Dispose();
    }

    // in all the remaining tests, make the doc count of the oldest segment
    // in dir large so that it is never merged in addIndexes()
    // case 1: no tail segments
    public virtual void TestNoTailSegments()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy(4);
        IndexWriter writer = NewWriter(dir, iwc);
        AddDocs(writer, 10);
        writer.AddIndexes(aux);
        AssertEquals(1040, writer.GetDocStats().MaxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1040);
        dir.Dispose();
        aux.Dispose();
    }

    // case 2: tail segments, invariants hold, no copy
    public virtual void TestNoCopySegments()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        iwc.MaxBufferedDocs = 9;
        iwc.MergePolicy = NewLogMergePolicy(4);
        IndexWriter writer = NewWriter(dir, iwc);
        AddDocs(writer, 2);
        writer.AddIndexes(aux);
        AssertEquals(1032, writer.GetDocStats().MaxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1032);
        dir.Dispose();
        aux.Dispose();
    }

    // case 3: tail segments, invariants hold, copy, invariants hold
    public virtual void TestNoMergeAfterCopy()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy(4);
        IndexWriter writer = NewWriter(dir, iwc);
        writer.AddIndexes(aux, new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(aux)));
        AssertEquals(1060, writer.GetDocStats().MaxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        // make sure the index is correct
        VerifyNumDocs(dir, 1060);
        dir.Dispose();
        aux.Dispose();
    }

    // case 4: tail segments, invariants hold, copy, invariants not hold
    public virtual void TestMergeAfterCopy()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        SetUpDirs(dir, aux, true);
        IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NoMergePolicy.Instance };
        IndexWriter writer = new IndexWriter(aux, dontMergeConfig);
        for (int i = 0; i < 20; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(aux);
        AssertEquals(10, reader.NumDocs);
        reader.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        iwc.MaxBufferedDocs = 4;
        iwc.MergePolicy = NewLogMergePolicy(4);
        writer = NewWriter(dir, iwc);
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now addIndexes");
        }

        writer.AddIndexes(aux, new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(aux)));
        AssertEquals(1020, writer.GetDocStats().MaxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
    }

    // case 5: tail segments, invariants not hold
    public virtual void TestMoreMerges()
    {
        // main directory
        Directory dir = NewDirectory();
        // auxiliary directory
        Directory aux = NewDirectory();
        Directory aux2 = NewDirectory();
        SetUpDirs(dir, aux, true);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.MaxBufferedDocs = 100;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = NewWriter(aux2, iwc);
        writer.AddIndexes(aux);
        AssertEquals(30, writer.GetDocStats().MaxDoc);
        AssertEquals(3, writer.SegmentCount);
        writer.Dispose();
        IndexWriterConfig dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NoMergePolicy.Instance };
        writer = new IndexWriter(aux, dontMergeConfig);
        for (int i = 0; i < 27; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(aux);
        AssertEquals(3, reader.NumDocs);
        reader.Dispose();
        dontMergeConfig = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NoMergePolicy.Instance };
        writer = new IndexWriter(aux2, dontMergeConfig);
        for (int i = 0; i < 8; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + i));
        }

        writer.Dispose();
        reader = DirectoryReader.Open(aux2);
        AssertEquals(22, reader.NumDocs);
        reader.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MaxBufferedDocs = 6;
        iwc1.MergePolicy = NewLogMergePolicy(4);
        writer = NewWriter(dir, iwc1);
        writer.AddIndexes(aux, aux2);
        AssertEquals(1040, writer.GetDocStats().MaxDoc);
        AssertEquals(1000, writer.MaxDoc(0));
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
    }

    private IndexWriter NewWriter(Directory dir, IndexWriterConfig conf)
    {
        conf.MergePolicy = new LogDocMergePolicy();
        IndexWriter writer = new IndexWriter(dir, conf);
        return writer;
    }

    private void AddDocs(IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.No));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs2(IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "bbb", Field.Store.No));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    private void VerifyNumDocs(Directory dir, int numDocs)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(numDocs, reader.MaxDoc);
        AssertEquals(numDocs, reader.NumDocs);
        reader.Dispose();
    }

    private void VerifyTermDocs(Directory dir, Term term, int numDocs)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        PostingsEnum postingsEnum = TestUtil.Docs(Random(), reader, term.field, term.bytes, null, PostingsEnum.None);
        int count = 0;
        while (postingsEnum.NextDoc() != DocIdSetIterator.NoMoreDocs)
            count++;
        AssertEquals(numDocs, count);
        reader.Dispose();
    }

    private void SetUpDirs(Directory dir, Directory aux)
    {
        SetUpDirs(dir, aux, false);
    }

    private void SetUpDirs(Directory dir, Directory aux, bool withID)
    {
        IndexWriter writer = null;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.MaxBufferedDocs = 1000;
        writer = NewWriter(dir, iwc);
        // add 1000 documents in 1 segment
        if (withID)
        {
            AddDocsWithID(writer, 1000, 0);
        }
        else
        {
            AddDocs(writer, 1000);
        }

        AssertEquals(1000, writer.GetDocStats().MaxDoc);
        AssertEquals(1, writer.SegmentCount);
        writer.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        iwc1.MaxBufferedDocs = 1000;
        iwc1.MergePolicy = NewLogMergePolicy(10);
        writer = NewWriter(aux, iwc1);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        // add 30 documents in 3 segments
        for (int i = 0; i < 3; i++)
        {
            if (withID)
            {
                AddDocsWithID(writer, 10, 10 * i);
            }
            else
            {
                AddDocs(writer, 10);
            }

            writer.Dispose();
            IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc2.OpenMode = OpenMode.Append;
            iwc2.MaxBufferedDocs = 1000;
            iwc2.MergePolicy = NewLogMergePolicy(10);
            writer = NewWriter(aux, iwc2);
            writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        }

        AssertEquals(30, writer.GetDocStats().MaxDoc);
        AssertEquals(3, writer.SegmentCount);
        writer.Dispose();
    }

    // LUCENE-1270
    public virtual void TestHangOnClose()
    {
        Directory dir = NewDirectory();
        LogByteSizeMergePolicy lmp = new LogByteSizeMergePolicy();
        lmp.MergeFactor = 100;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 5;
        iwc.MergePolicy = lmp;
        IndexWriter writer = new IndexWriter(dir, iwc);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        doc.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType));
        for (int i = 0; i < 60; i++)
            writer.AddDocument(doc);
        Document doc2 = new Document();
        FieldType customType2 = new FieldType();
        customType2.IsStored = true;
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        doc2.Add(NewField("content", "aaa bbb ccc ddd eee fff ggg hhh iii", customType2));
        for (int i = 0; i < 10; i++)
            writer.AddDocument(doc2);
        writer.Dispose();
        Directory dir2 = NewDirectory();
        lmp = new LogByteSizeMergePolicy();
        lmp.MinMergeMB = 0.0001;
        lmp.MergeFactor = 4;
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MergeScheduler = new SerialMergeScheduler();
        iwc1.MergePolicy = lmp;
        writer = new IndexWriter(dir2, iwc1);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        writer.AddIndexes(dir);
        writer.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    // TODO: these are also in TestIndexWriter... add a simple doc-writing method
    // like this to LuceneTestCase?
    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.No));
        writer.AddDocument(doc);
    }

    private class ConcurrentAddIndexesMergePolicy : TieredMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            // create a oneMerge for each reader to let them get concurrently processed by addIndexes()
            MergePolicy.MergeSpecification mergeSpec = new MergePolicy.MergeSpecification();
            foreach (CodecReader reader in readers)
            {
                mergeSpec.Add(new MergePolicy.OneMerge(reader));
            }

            if (LuceneTestCaseParent.Verbose)
            {
                JavaSystem.Out.Println("No. of addIndexes merges returned by MergePolicy: " + mergeSpec.Merges.Count);
            }

            return mergeSpec;
        }
    }

    private class AddIndexesWithReadersSetup
    {
        internal Directory dir, destDir;
        internal IndexWriter destWriter;
        internal readonly DirectoryReader[] readers;
        internal readonly int AddedDocsPerReader = 15;
        internal readonly int InitDocs = 25;
        internal readonly int NumReaders = 15;
        public AddIndexesWithReadersSetup(TestAddIndexes pclass, MergeScheduler ms, MergePolicy mp)
        {
            this.pclass = pclass;
            dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
            IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxBufferedDocs = 2 });
            for (int i = 0; i < AddedDocsPerReader; i++)
                this.pclass.AddDoc(writer);
            writer.Dispose();
            destDir = NewDirectory();
            IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = mp;
            iwc.MergeScheduler = ms;
            destWriter = new IndexWriter(destDir, iwc);
            for (int i = 0; i < InitDocs; i++)
                this.pclass.AddDoc(destWriter);
            destWriter.Commit();
            readers = new DirectoryReader[NumReaders];
            for (int i = 0; i < NumReaders; i++)
                readers[i] = DirectoryReader.Open(dir);
        }

        public virtual void CloseAll()
        {
            destWriter.Dispose();
            for (int i = 0; i < NumReaders; i++)
                readers[i].Dispose();
            destDir.Dispose();
            dir.Dispose();
        }

        private readonly TestAddIndexes pclass;
    }

    public virtual void TestAddIndexesWithConcurrentMerges()
    {
        ConcurrentAddIndexesMergePolicy mp = new ConcurrentAddIndexesMergePolicy();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(this, new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.InitDocs + c.NumReaders * c.AddedDocsPerReader, reader.NumDocs);
        }

        c.CloseAll();
    }

    private class PartialMergeScheduler : MergeScheduler
    {
        internal int mergesToDo;
        internal int mergesTriggered = 0;
        public PartialMergeScheduler(int mergesToDo)
        {
            this.mergesToDo = mergesToDo;
            if (LuceneTestCaseParent.Verbose)
            {
                JavaSystem.Out.Println("PartialMergeScheduler configured to mark all merges as failed, " + "after triggering [" + mergesToDo + "] merges.");
            }
        }

        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                if (mergesTriggered >= mergesToDo)
                {
                    merge.Dispose(false, false, (_) =>
                    {
                    });
                    mergeSource.OnMergeFinished(merge);
                }
                else
                {
                    mergeSource.Merge(merge);
                    mergesTriggered++;
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestAddIndexesWithPartialMergeFailures()
    {
        IList<MergePolicy.OneMerge> merges = new List<MergePolicy.OneMerge>();
        ConcurrentAddIndexesMergePolicy mp = new AnonymousConcurrentAddIndexesMergePolicy(merges);
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(this, new PartialMergeScheduler(2), mp);
        AssertThrows(typeof(Exception), () => TestUtil.AddIndexesSlowly(c.destWriter, c.readers));
        c.destWriter.Commit();
        // verify no docs got added and all interim files from successful merges have been deleted
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.InitDocs, reader.NumDocs);
        }

        foreach (MergePolicy.OneMerge merge in merges)
        {
            if (merge.MergeInfo != null)
            {
                AssertFalse(Set.Of(c.destDir.ListAll()).ContainsAll(merge.MergeInfo.GetFiles()));
            }
        }

        c.CloseAll();
    }

    private sealed class AnonymousConcurrentAddIndexesMergePolicy : ConcurrentAddIndexesMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            MergePolicy.MergeSpecification spec = base.FindMerges(readers);
            merges.AddAll(spec.Merges);
            return spec;
        }

        private readonly IList<MergePolicy.OneMerge> merges;
        public AnonymousConcurrentAddIndexesMergePolicy(IList<MergePolicy.OneMerge> merges)
        {
            this.merges = merges;
        }
    }

    public virtual void TestAddIndexesWithNullMergeSpec()
    {
        MergePolicy mp = new AnonymousTieredMergePolicy();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(this, new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.InitDocs, reader.NumDocs);
        }

        c.CloseAll();
    }

    private sealed class AnonymousTieredMergePolicy : TieredMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            return null;
        }
    }

    public virtual void TestAddIndexesWithEmptyMergeSpec()
    {
        MergePolicy mp = new AnonymousTieredMergePolicy1();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(this, new ConcurrentMergeScheduler(), mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        c.destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(c.destDir))
        {
            AssertEquals(c.InitDocs, reader.NumDocs);
        }

        c.CloseAll();
    }

    private sealed class AnonymousTieredMergePolicy1 : TieredMergePolicy
    {
        public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            return new MergePolicy.MergeSpecification();
        }
    }

    private class CountingSerialMergeScheduler : MergeScheduler
    {
        internal int explicitMerges = 0;
        internal int addIndexesMerges = 0;
        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                mergeSource.Merge(merge);
                if (trigger == MergeTrigger.Explicit)
                {
                    explicitMerges++;
                }

                if (trigger == MergeTrigger.AddIndexes)
                {
                    addIndexesMerges++;
                }
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestAddIndexesWithEmptyReaders()
    {
        Directory destDir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new ConcurrentAddIndexesMergePolicy();
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        iwc.MergeScheduler = ms;
        IndexWriter destWriter = new IndexWriter(destDir, iwc);
        int initialDocs = 15;
        for (int i = 0; i < initialDocs; i++)
            AddDoc(destWriter);
        destWriter.Commit();
        // create empty readers
        Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        writer.Dispose();
        int numReaders = 20;
        DirectoryReader[] readers = new DirectoryReader[numReaders];
        for (int i = 0; i < numReaders; i++)
            readers[i] = DirectoryReader.Open(dir);
        TestUtil.AddIndexesSlowly(destWriter, readers);
        destWriter.Commit();
        // verify no docs were added
        using (IndexReader reader = DirectoryReader.Open(destDir))
        {
            AssertEquals(initialDocs, reader.NumDocs);
        }

        // verify no merges were triggered
        AssertEquals(0, ms.addIndexesMerges);
        destWriter.Dispose();
        for (int i = 0; i < numReaders; i++)
            readers[i].Dispose();
        destDir.Dispose();
        dir.Dispose();
    }

    public virtual void TestCascadingMergesTriggered()
    {
        ConcurrentAddIndexesMergePolicy mp = new ConcurrentAddIndexesMergePolicy();
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        AddIndexesWithReadersSetup c = new AddIndexesWithReadersSetup(this, ms, mp);
        TestUtil.AddIndexesSlowly(c.destWriter, c.readers);
        AssertTrue(ms.explicitMerges > 0);
        c.CloseAll();
    }

    public virtual void TestAddIndexesHittingMaxDocsLimit()
    {
        int writerMaxDocs = 15;
        IndexWriter.SetMaxDocs(writerMaxDocs);
        // create destination writer
        Directory destDir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = new ConcurrentAddIndexesMergePolicy();
        CountingSerialMergeScheduler ms = new CountingSerialMergeScheduler();
        iwc.MergeScheduler = ms;
        IndexWriter destWriter = new IndexWriter(destDir, iwc);
        for (int i = 0; i < writerMaxDocs; i++)
            AddDoc(destWriter);
        destWriter.Commit();
        // create readers to add
        Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 10; i++)
            AddDoc(writer);
        writer.Dispose();
        int numReaders = 20;
        DirectoryReader[] readers = new DirectoryReader[numReaders];
        for (int i = 0; i < numReaders; i++)
            readers[i] = DirectoryReader.Open(dir);
        bool success = false;
        try
        {
            TestUtil.AddIndexesSlowly(destWriter, readers);
            success = true;
        }
        catch (ArgumentException e)
        {
            AssertTrue(e.GetMessage().Contains("number of documents in the index cannot exceed " + writerMaxDocs));
        }

        AssertFalse(success);
        // verify no docs were added
        destWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(destDir))
        {
            AssertEquals(writerMaxDocs, reader.NumDocs);
        }

        destWriter.Dispose();
        for (int i = 0; i < numReaders; i++)
            readers[i].Dispose();
        destDir.Dispose();
        dir.Dispose();
    }

    private abstract class RunAddIndexesThreads
    {
        internal Directory dir, dir2;
        internal static readonly int NumInitDocs = 17;
        internal IndexWriter writer2;
        internal readonly IList<Exception> failures = new List<Exception>();
        internal volatile bool didClose;
        internal readonly DirectoryReader[] readers;
        internal readonly int NumCopy;
        internal readonly ThreadWrapper[] threads;
        public RunAddIndexesThreads(TestAddIndexes pclass, int numCopy)
        {
            this.pclass = pclass;
            NumCopy = numCopy;
            dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
            IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxBufferedDocs = 2 });
            for (int i = 0; i < NumInitDocs; i++)
                this.pclass.AddDoc(writer);
            writer.Dispose();
            dir2 = NewDirectory();
            MergePolicy mp = new ConcurrentAddIndexesMergePolicy();
            IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = mp;
            writer2 = new IndexWriter(dir2, iwc);
            writer2.Commit();
            readers = new DirectoryReader[NumCopy];
            for (int i = 0; i < NumCopy; i++)
                readers[i] = DirectoryReader.Open(dir);
            int numThreads = TestNightly ? 5 : 2;
            threads = new ThreadWrapper[numThreads];
        }

        internal virtual void LaunchThreads(int numIter)
        {
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i] = new AnonymousThreadWrapper(this, numIter);
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Start();
            }
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public override void Run()
            {
                try
                {
                    Directory[] dirs = new Directory[this.pclass.NumCopy];
                    for (int k = 0; k < this.pclass.NumCopy; k++)
                        dirs[k] = new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(this.pclass.dir));
                    int j = 0;
                    while (true)
                    {
                        // System.out.println(Thread.currentThread().getName() + ": iter j=" + j);
                        if (numIter > 0 && j == numIter)
                            break;
                        this.pclass.DoBody(j++, dirs);
                    }
                }
                catch (Exception t)
                {
                    this.pclass.Handle(t);
                }
            }

            private readonly RunAddIndexesThreads pclass;
            private readonly int numIter;
            public AnonymousThreadWrapper(RunAddIndexesThreads pclass, int numIter)
            {
                this.pclass = pclass;
                this.numIter = numIter;
            }
        }

        internal virtual void JoinThreads()
        {
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }

        internal virtual void Dispose(bool doWait)
        {
            didClose = true;
            if (doWait == false)
            {
                writer2.Rollback();
            }
            else
            {
                writer2.Dispose();
            }
        }

        internal virtual void CloseDir()
        {
            for (int i = 0; i < NumCopy; i++)
                readers[i].Dispose();
            dir2.Dispose();
        }

        internal abstract void DoBody(int j, Directory[] dirs);
        internal abstract void Handle(Exception t);
        private readonly TestAddIndexes pclass;
    }

    private class CommitAndAddIndexes : RunAddIndexesThreads
    {
        public CommitAndAddIndexes(TestAddIndexes pclass, int numCopy) : base(pclass, numCopy)
        {
        }

        internal override void Handle(Exception t)
        {
            t.PrintStackTrace(JavaSystem.Out);
            lock (failures)
            {
                failures.Add(t);
            }
        }

        internal override void DoBody(int j, Directory[] dirs)
        {
            switch (j % 5)
            {
                case 0:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: addIndexes(Dir[]) then full merge");
                    }

                    writer2.AddIndexes(dirs);
                    try
                    {
                        writer2.ForceMerge(1);
                    }
                    catch (IOException ioe)
                    {
                        if (ioe.GetCause() is MergePolicy.MergeAbortedException)
                        {
                        }
                        else
                        {
                            throw;
                        }
                    }

                    break;
                case 1:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: addIndexes(Dir[])");
                    }

                    writer2.AddIndexes(dirs);
                    break;
                case 2:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: addIndexes(LeafReader[])");
                    }

                    TestUtil.AddIndexesSlowly(writer2, readers);
                    break;
                case 3:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: addIndexes(Dir[]) then maybeMerge");
                    }

                    writer2.AddIndexes(dirs);
                    writer2.MaybeMerge();
                    break;
                case 4:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": TEST: commit");
                    }

                    writer2.Commit();
                    break;
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & commits
    // from multiple threads
    public virtual void TestAddIndexesWithThreads()
    {
        int NUM_ITER = TestNightly ? 15 : 5;
        int NUM_COPY = 3;
        CommitAndAddIndexes c = new CommitAndAddIndexes(this, NUM_COPY);
        c.LaunchThreads(NUM_ITER);
        for (int i = 0; i < 100; i++)
            AddDoc(c.writer2);
        c.JoinThreads();
        int expectedNumDocs = 100 + NUM_COPY * (4 * NUM_ITER / 5) * c.threads.Length * RunAddIndexesThreads.NumInitDocs;
        AssertEquals("expected num docs don't match - failures: " + JavaText.Format(c.failures), expectedNumDocs, c.writer2.GetDocStats().NumDocs);
        c.Dispose(true);
        AssertTrue("found unexpected failures: " + JavaText.Format(c.failures), c.failures.IsEmpty());
        IndexReader reader = DirectoryReader.Open(c.dir2);
        AssertEquals(expectedNumDocs, reader.NumDocs);
        reader.Dispose();
        c.CloseDir();
    }

    private class CommitAndAddIndexes2 : CommitAndAddIndexes
    {
        public CommitAndAddIndexes2(TestAddIndexes pclass, int numCopy) : base(pclass, numCopy)
        {
        }

        internal override void Handle(Exception t)
        {
            if (!(t is ObjectDisposedException) && !(t is NullReferenceException))
            {
                t.PrintStackTrace(JavaSystem.Out);
                lock (failures)
                {
                    failures.Add(t);
                }
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    public virtual void TestAddIndexesWithClose()
    {
        int NUM_COPY = 3;
        CommitAndAddIndexes2 c = new CommitAndAddIndexes2(this, NUM_COPY);
        // c.writer2.setInfoStream(System.out);
        c.LaunchThreads(-1);
        // Close w/o first stopping/joining the threads
        c.Dispose(true);
        c.JoinThreads();
        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    private class CommitAndAddIndexes3 : RunAddIndexesThreads
    {
        public CommitAndAddIndexes3(TestAddIndexes pclass, int numCopy) : base(pclass, numCopy)
        {
        }

        internal override void DoBody(int j, Directory[] dirs)
        {
            switch (j % 5)
            {
                case 0:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: " + Thread.CurrentThread.GetName() + ": addIndexes + full merge");
                    }

                    writer2.AddIndexes(dirs);
                    writer2.ForceMerge(1);
                    break;
                case 1:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: " + Thread.CurrentThread.GetName() + ": addIndexes");
                    }

                    writer2.AddIndexes(dirs);
                    break;
                case 2:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: " + Thread.CurrentThread.GetName() + ": addIndexes(LR[])");
                    }

                    TestUtil.AddIndexesSlowly(writer2, readers);
                    break;
                case 3:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: " + Thread.CurrentThread.GetName() + ": full merge");
                    }

                    writer2.ForceMerge(1);
                    break;
                case 4:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: " + Thread.CurrentThread.GetName() + ": commit");
                    }

                    writer2.Commit();
                    break;
            }
        }

        internal override void Handle(Exception t)
        {
            bool report = true;
            if (t is ObjectDisposedException || t is MergePolicy.MergeAbortedException || t is NullReferenceException)
            {
                report = !didClose;
            }
            else if (t is FileNotFoundException || t is FileNotFoundException)
            {
                report = !didClose;
            }
            else if (t is IOException)
            {
                Exception t2 = t.GetCause();
                if (t2 is MergePolicy.MergeAbortedException)
                {
                    report = !didClose;
                }
            }

            if (report)
            {
                t.PrintStackTrace(JavaSystem.Out);
                lock (failures)
                {
                    failures.Add(t);
                }
            }
        }
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestAddIndexesWithCloseNoWait()
    {
        int NUM_COPY = 50;
        CommitAndAddIndexes3 c = new CommitAndAddIndexes3(this, NUM_COPY);
        c.LaunchThreads(-1);
        Thread.Sleep(TestUtil.NextInt(Random(), 10, 500));
        // Close w/o first stopping/joining the threads
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now close(false)");
        }

        c.Dispose(false);
        c.JoinThreads();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: done join threads");
        }

        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    // LUCENE-1335: test simultaneous addIndexes & close
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestAddIndexesWithRollback()
    {
        int NUM_COPY = TestNightly ? 50 : 5;
        CommitAndAddIndexes3 c = new CommitAndAddIndexes3(this, NUM_COPY);
        c.LaunchThreads(-1);
        Thread.Sleep(TestUtil.NextInt(Random(), 10, 500));
        // Close w/o first stopping/joining the threads
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now force rollback");
        }

        c.didClose = true;
        MergeScheduler ms = c.writer2.Config.MergeScheduler;
        c.writer2.Rollback();
        c.JoinThreads();
        if (ms is ConcurrentMergeScheduler)
        {
            AssertEquals(0, ((ConcurrentMergeScheduler)ms).MergeThreadCount);
        }

        c.CloseDir();
        AssertTrue(c.failures.Count == 0);
    }

    // LUCENE-2996: tests that addIndexes(IndexReader) applies existing deletes correctly.
    public virtual void TestExistingDeletes()
    {
        Directory[] dirs = new Directory[2];
        for (int i = 0; i < dirs.Length; i++)
        {
            dirs[i] = NewDirectory();
            IndexWriterConfig subconf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            IndexWriter subwriter = new IndexWriter(dirs[i], subconf);
            Document doc = new Document();
            doc.Add(new StringField("id", "myid", Field.Store.No));
            subwriter.AddDocument(doc);
            subwriter.Dispose();
        }

        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter writer = new IndexWriter(dirs[0], conf);
        // Now delete the document
        writer.DeleteDocuments(new Term("id", "myid"));
        using (DirectoryReader r = DirectoryReader.Open(dirs[1]))
        {
            TestUtil.AddIndexesSlowly(writer, r);
        }

        writer.Commit();
        AssertEquals("Documents from the incoming index should not have been deleted", 1, writer.GetDocStats().NumDocs);
        writer.Dispose();
        foreach (Directory dir in dirs)
        {
            dir.Dispose();
        }
    }

    // just like addDocs but with ID, starting from docStart
    private void AddDocsWithID(IndexWriter writer, int numDocs, int docStart)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.No));
            doc.Add(NewTextField("id", "" + (docStart + i), Field.Store.Yes));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            writer.AddDocument(doc);
        }
    }

    public virtual void TestSimpleCaseCustomCodec()
    {
        // main directory
        Directory dir = NewDirectory();
        // two auxiliary directories
        Directory aux = NewDirectory();
        Directory aux2 = NewDirectory();
        Codec codec = new CustomPerFieldCodec();
        IndexWriter writer = null;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.Codec = codec;
        writer = NewWriter(dir, iwc);
        // add 100 documents
        AddDocsWithID(writer, 100, 0);
        AssertEquals(100, writer.GetDocStats().MaxDoc);
        writer.Commit();
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        iwc1.Codec = codec;
        iwc1.MaxBufferedDocs = 10;
        iwc1.MergePolicy = NewLogMergePolicy();
        writer = NewWriter(aux, iwc1);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        // add 40 documents in separate files
        AddDocs(writer, 40);
        AssertEquals(40, writer.GetDocStats().MaxDoc);
        writer.Commit();
        writer.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.OpenMode = OpenMode.Create;
        iwc2.Codec = codec;
        writer = NewWriter(aux2, iwc2);
        // add 40 documents in compound files
        AddDocs2(writer, 50);
        AssertEquals(50, writer.GetDocStats().MaxDoc);
        writer.Commit();
        writer.Dispose();
        // test doc count before segments are merged
        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc3.OpenMode = OpenMode.Append;
        iwc3.Codec = codec;
        writer = NewWriter(dir, iwc3);
        AssertEquals(100, writer.GetDocStats().MaxDoc);
        writer.AddIndexes(aux, aux2);
        AssertEquals(190, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        dir.Dispose();
        aux.Dispose();
        aux2.Dispose();
    }

    private sealed class CustomPerFieldCodec : AssertingCodec
    {
        private readonly PostingsFormat directFormat = Codecs.PostingsFormat.ForName("Direct");
        private readonly PostingsFormat defaultFormat = TestUtil.GetDefaultPostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if (field.Equals("id"))
            {
                return directFormat;
            }
            else
            {
                return defaultFormat;
            }
        }
    }

    // LUCENE-2790: tests that the non CFS files were deleted by addIndexes
    public virtual void TestNonCFSLeftovers()
    {
        Directory[] dirs = new Directory[2];
        for (int i = 0; i < dirs.Length; i++)
        {
            dirs[i] = new ByteBuffersDirectory();
            IndexWriter w = new IndexWriter(dirs[i], new IndexWriterConfig(new MockAnalyzer(Random())));
            Document d = new Document();
            FieldType customType = new FieldType(TextField.TypeStored);
            customType.StoreTermVectors = true;
            d.Add(new Field("c", "v", customType));
            w.AddDocument(d);
            w.Dispose();
        }

        DirectoryReader[] readers = new DirectoryReader[]
        {
            DirectoryReader.Open(dirs[0]),
            DirectoryReader.Open(dirs[1])
        };
        MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NewLogMergePolicy() };
        // Force creation of CFS:
        conf.Codec.CompoundFormat.ShouldUseCompoundFile = true;
        conf.Codec.CompoundFormat.MaxCFSSegmentSizeMB = double.PositiveInfinity;
        IndexWriter w3 = new IndexWriter(dir, conf);
        TestUtil.AddIndexesSlowly(w3, readers);
        w3.Dispose();
        // we should now see segments_X,
        // _Y.cfs,_Y.cfe, _Z.si
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals("Only one compound segment should exist", 1, sis.Count());
        AssertTrue(sis.GetInfo(0).Info.UseCompoundFile);
        dir.Dispose();
    }

    private sealed class UnRegisteredCodec : FilterCodec
    {
        public UnRegisteredCodec() : base("NotRegistered", TestUtil.GetDefaultCodec())
        {
        }
    }

    /*
     * simple test that ensures we getting expected exceptions
     */
    public virtual void TestAddIndexMissingCodec()
    {
        BaseDirectoryWrapper toAdd = NewDirectory();
        // Disable checkIndex, else we get an exception because
        // of the unregistered codec:
        toAdd.SetCheckIndexOnClose(false);
        {
            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.Codec = new UnRegisteredCodec();
            IndexWriter w = new IndexWriter(toAdd, conf);
            Document doc = new Document();
            FieldType customType = new FieldType();
            customType.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
            doc.Add(NewField("foo", "bar", customType));
            w.AddDocument(doc);
            w.Dispose();
        }

        {
            Directory dir = NewDirectory();
            IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
            conf.Codec = TestUtil.AlwaysPostingsFormat(new DirectPostingsFormat());
            IndexWriter w = new IndexWriter(dir, conf);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
            {
                w.AddIndexes(toAdd);
            });
            w.Dispose();
            IndexReader open = DirectoryReader.Open(dir);
            AssertEquals(0, open.NumDocs);
            open.Dispose();
            dir.Dispose();
        }

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            DirectoryReader.Open(toAdd);
        });
        toAdd.Dispose();
    }

    // LUCENE-3575
    public virtual void TestFieldNamesChanged()
    {
        Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        Document doc = new Document();
        doc.Add(NewStringField("f1", "doc1 field1", Field.Store.Yes));
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        w.AddDocument(doc);
        DirectoryReader r1 = w.GetReader();
        w.Dispose();
        Directory d2 = NewDirectory();
        w = new RandomIndexWriter(Random(), d2);
        doc = new Document();
        doc.Add(NewStringField("f2", "doc2 field2", Field.Store.Yes));
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        w.AddDocument(doc);
        DirectoryReader r2 = w.GetReader();
        w.Dispose();
        Directory d3 = NewDirectory();
        w = new RandomIndexWriter(Random(), d3);
        TestUtil.AddIndexesSlowly(w.w, r1, r2);
        r1.Dispose();
        d1.Dispose();
        r2.Dispose();
        d2.Dispose();
        IndexReader r3 = w.GetReader();
        w.Dispose();
        AssertEquals(2, r3.NumDocs);
        StoredFields storedFields = r3.GetStoredFields();
        for (int docID = 0; docID < 2; docID++)
        {
            Document d = storedFields.GetDocument(docID);
            if (d["id"].Equals("1"))
            {
                AssertEquals("doc1 field1", d["f1"]);
            }
            else
            {
                AssertEquals("doc2 field2", d["f2"]);
            }
        }

        r3.Dispose();
        d3.Dispose();
    }

    public virtual void TestAddEmpty()
    {
        Directory d1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d1);
        w.AddIndexes(new CodecReader[0]);
        w.Dispose();
        DirectoryReader dr = DirectoryReader.Open(d1);
        foreach (LeafReaderContext ctx in dr.Leaves)
        {
            AssertTrue("empty segments should be dropped by addIndexes", ctx.Reader.MaxDoc > 0);
        }

        dr.Dispose();
        d1.Dispose();
    }

    // Currently it's impossible to end up with a segment with all documents
    // deleted, as such segments are dropped. Still, to validate that addIndexes
    // works with such segments, or readers that end up in such state, we fake an
    // all deleted segment.
    public virtual void TestFakeAllDeleted()
    {
        Directory src = NewDirectory(), dest = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), src);
        w.AddDocument(new Document());
        LeafReader allDeletedReader = new AllDeletedFilterReader(w.GetReader().Leaves[0].Reader);
        w.Dispose();
        w = new RandomIndexWriter(Random(), dest);
        w.AddIndexes(SlowCodecReaderWrapper.Wrap(allDeletedReader));
        w.Dispose();
        DirectoryReader dr = DirectoryReader.Open(src);
        foreach (LeafReaderContext ctx in dr.Leaves)
        {
            AssertTrue("empty segments should be dropped by addIndexes", ctx.Reader.MaxDoc > 0);
        }

        dr.Dispose();
        allDeletedReader.Dispose();
        src.Dispose();
        dest.Dispose();
    }

    /// <summary>
    /// Make sure an open IndexWriter on an incoming Directory causes a LockObtainFailedException
    /// </summary>
    public virtual void TestLocksBlock()
    {
        Directory src = NewDirectory();
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), src);
        w1.AddDocument(new Document());
        w1.Commit();
        Directory dest = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dest, iwc);
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), () =>
        {
            w2.AddIndexes(src);
        });
        w1.Dispose();
        w2.Dispose();
        IOUtils.Dispose(src, dest);
    }

    public virtual void TestIllegalIndexSortChange1()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexSort = new Sort(new SortField("foo", SortFieldType.Int));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        w1.AddDocument(new Document());
        w1.Commit();
        w1.AddDocument(new Document());
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.IndexSort = new Sort(new SortField("foo", SortFieldType.String));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes(dir1);
        }).GetMessage();
        AssertEquals("cannot change index sort from <int: \"foo\"> to <string: \"foo\">", message);
        IOUtils.Dispose(dir1, w2, dir2);
    }

    public virtual void TestIllegalIndexSortChange2()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexSort = new Sort(new SortField("foo", SortFieldType.Int));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        w1.AddDocument(new Document());
        w1.Commit();
        w1.AddDocument(new Document());
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.IndexSort = new Sort(new SortField("foo", SortFieldType.String));
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes((SegmentReader)GetOnlyLeafReader(r1));
        }).GetMessage();
        AssertEquals("cannot change index sort from <int: \"foo\"> to <string: \"foo\">", message);
        IOUtils.Dispose(r1, dir1, w2, dir2);
    }

    public virtual void TestAddIndexesDVUpdateSameSegmentName()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w1 = new IndexWriter(dir1, iwc1);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        w1.AddDocument(doc);
        w1.Flush();
        w1.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("soft_delete", 1));
        w1.Commit();
        w1.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, iwc2);
        w2.AddIndexes(dir1);
        w2.Commit();
        w2.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now open w3");
        }

        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        if (Verbose)
        {
            iwc3.InfoStream = new PrintStreamInfoStream(JavaSystem.Out);
        }

        IndexWriter w3 = new IndexWriter(dir2, iwc3);
        w3.Dispose();
        iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        w3 = new IndexWriter(dir2, iwc3);
        w3.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndexesDVUpdateNewSegmentName()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w1 = new IndexWriter(dir1, iwc1);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        w1.AddDocument(doc);
        w1.Flush();
        w1.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField("soft_delete", 1));
        w1.Commit();
        w1.Dispose();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, iwc2);
        w2.AddDocument(new Document());
        w2.Commit();
        w2.AddIndexes(dir1);
        w2.Commit();
        w2.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now open w3");
        }

        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        if (Verbose)
        {
            iwc3.InfoStream = new PrintStreamInfoStream(JavaSystem.Out);
        }

        IndexWriter w3 = new IndexWriter(dir2, iwc3);
        w3.Dispose();
        iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        w3 = new IndexWriter(dir2, iwc3);
        w3.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestAddIndicesWithSoftDeletes()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SoftDeletesField = "soft_delete";
        IndexWriter writer = new IndexWriter(dir1, iwc1);
        for (int i = 0; i < 30; i++)
        {
            Document doc = new Document();
            int docID = Random().NextInt(5);
            doc.Add(new StringField("id", "" + docID, Field.Store.Yes));
            writer.SoftUpdateDocument(new Term("id", "" + docID), doc, new NumericDocValuesField("soft_delete", 1));
            if (Random().NextBoolean())
            {
                writer.Flush();
            }
        }

        writer.Commit();
        writer.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir1);
        // wrappedReader filters out soft deleted docs
        DirectoryReader wrappedReader = new SoftDeletesDirectoryReaderWrapper(reader, "soft_delete");
        Directory dir2 = NewDirectory();
        int numDocs = reader.NumDocs;
        int maxDoc = reader.MaxDoc;
        AssertEquals(numDocs, maxDoc);
        iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SoftDeletesField = "soft_delete";
        writer = new IndexWriter(dir2, iwc1);
        CodecReader[] readers = new CodecReader[reader.Leaves.Count];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = (CodecReader)reader.Leaves[i].Reader;
        }

        writer.AddIndexes(readers);
        AssertEquals(wrappedReader.NumDocs, writer.GetDocStats().NumDocs);
        AssertEquals(maxDoc, writer.GetDocStats().MaxDoc);
        writer.Commit();
        int softDeleteCount = writer.CloneSegmentInfos().AsList().Stream().MapToInt(v => v.SoftDelCount).Sum();
        AssertEquals(maxDoc - wrappedReader.NumDocs, softDeleteCount);
        writer.Dispose();
        Directory dir3 = NewDirectory();
        iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SoftDeletesField = "soft_delete";
        writer = new IndexWriter(dir3, iwc1);
        // Resize as some fully deleted sub-readers might be dropped in the wrappedReader
        readers = new CodecReader[wrappedReader.Leaves.Count];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = (CodecReader)wrappedReader.Leaves[i].Reader;
        }

        writer.AddIndexes(readers);
        AssertEquals(wrappedReader.NumDocs, writer.GetDocStats().NumDocs);
        // soft deletes got filtered out when wrappedReader(s) were added.
        AssertEquals(wrappedReader.NumDocs, writer.GetDocStats().MaxDoc);
        IOUtils.Dispose(reader, writer, dir3, dir2, dir1);
    }

    public virtual void TestAddIndicesWithBlocks()
    {
        bool[] addHasBlocksPerm = new[]
        {
            true,
            true,
            false,
            false
        };
        bool[] baseHasBlocksPerm = new[]
        {
            true,
            false,
            true,
            false
        };
        for (int perm = 0; perm < addHasBlocksPerm.Length; perm++)
        {
            bool addHasBlocks = addHasBlocksPerm[perm];
            bool baseHasBlocks = baseHasBlocksPerm[perm];
            using (Directory dir = NewDirectory())
            {
                using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
                {
                    int numBlocks = Random().NextInt(1, 10);
                    for (int i = 0; i < numBlocks; i++)
                    {
                        int numDocs = baseHasBlocks ? Random().NextInt(2, 10) : 1;
                        IList<Document> docs = new List<Document>();
                        for (int j = 0; j < numDocs; j++)
                        {
                            Document doc = new Document();
                            int value = Random().NextInt(5);
                            doc.Add(new StringField("value", "" + value, Field.Store.Yes));
                            docs.Add(doc);
                        }

                        writer.AddDocuments(docs);
                    }

                    writer.Commit();
                }

                using (Directory addDir = NewDirectory())
                {
                    int numBlocks = Random().NextInt(1, 10);
                    using (RandomIndexWriter writer = new RandomIndexWriter(Random(), addDir))
                    {
                        for (int i = 0; i < numBlocks; i++)
                        {
                            int numDocs = addHasBlocks ? Random().NextInt(2, 10) : 1;
                            IList<Document> docs = new List<Document>();
                            for (int j = 0; j < numDocs; j++)
                            {
                                Document doc = new Document();
                                int value = Random().NextInt(5);
                                doc.Add(new StringField("value", "" + value, Field.Store.Yes));
                                docs.Add(doc);
                            }

                            writer.AddDocuments(docs);
                        }

                        writer.Commit();
                    }

                    using (IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig()))
                    {
                        if (Random().NextBoolean())
                        {
                            writer.AddIndexes(addDir);
                        }
                        else
                        {
                            using (DirectoryReader reader = DirectoryReader.Open(addDir))
                            {
                                CodecReader[] readers = new CodecReader[reader.Leaves.Count];
                                for (int i = 0; i < readers.Length; i++)
                                {
                                    readers[i] = (CodecReader)reader.Leaves[i].Reader;
                                }

                                writer.AddIndexes(readers);
                            }
                        }

                        writer.ForceMerge(1, true);
                    }

                    using (DirectoryReader reader = DirectoryReader.Open(dir))
                    {
                        SegmentReader codecReader = (SegmentReader)reader.Leaves[0].Reader;
                        AssertEquals(1, reader.Leaves.Count);
                        if (addHasBlocks || baseHasBlocks)
                        {
                            AssertTrue("addHasBlocks: " + addHasBlocks + " baseHasBlocks: " + baseHasBlocks, codecReader.SegmentInfo.Info.HasBlocks);
                        }
                        else
                        {
                            AssertFalse(codecReader.SegmentInfo.Info.HasBlocks);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestSetDiagnostics()
    {
        MergePolicy myMergePolicy = new AnonymousFilterMergePolicy(NewLogMergePolicy(4));
        Directory sourceDir = NewDirectory();
        using (IndexWriter w = new IndexWriter(sourceDir, NewIndexWriterConfig()))
        {
            Document doc = new Document();
            w.AddDocument(doc);
        }

        DirectoryReader reader = DirectoryReader.Open(sourceDir);
        CodecReader codecReader = SlowCodecReaderWrapper.Wrap(reader.Leaves[0].Reader);
        Directory targetDir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = myMergePolicy;
        using (IndexWriter w = new IndexWriter(targetDir, iwc))
        {
            w.AddIndexes(codecReader);
        }

        SegmentInfos si = SegmentInfos.ReadLatestCommit(targetDir);
        AssertNotEquals(0, si.Count());
        foreach (SegmentCommitInfo sci in si)
        {
            AssertEquals(IndexWriter.SourceAddindexesReaders, sci.Info.Diagnostics[IndexWriter.Source]);
            AssertEquals("my_merge_policy", sci.Info.Diagnostics["merge_policy"]);
        }

        reader.Dispose();
        targetDir.Dispose();
        sourceDir.Dispose();
    }

    private sealed class AnonymousOneMerge : MergePolicy.OneMerge
    {
        public AnonymousOneMerge(MergePolicy.OneMerge oneMerge) : base(oneMerge)
        {
        }

        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            base.SetMergeInfo(info);
            info.Info.AddDiagnostics(Collections.SingletonMap("merge_policy", "my_merge_policy"));
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

        public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
        {
            MergePolicy.MergeSpecification spec = base.FindMerges(readers);
            if (spec == null)
            {
                return null;
            }

            MergePolicy.MergeSpecification newSpec = new MergePolicy.MergeSpecification();
            foreach (MergePolicy.OneMerge merge in spec.Merges)
            {
                newSpec.Add(new AnonymousOneMerge(merge));
            }

            return newSpec;
        }
    }

    public virtual void TestIllegalParentDocChange()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.ParentField = "foobar";
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        Document parent = new Document();
        w1.AddDocuments(Arrays.AsList(new Document(), new Document(), parent));
        w1.Commit();
        w1.AddDocuments(Arrays.AsList(new Document(), new Document(), parent));
        w1.Commit();
        // so the index sort is in fact burned into the index:
        w1.ForceMerge(1);
        w1.Dispose();
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.ParentField = "foo";
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes((SegmentReader)GetOnlyLeafReader(r1));
        }).GetMessage();
        AssertEquals("can't add field [foobar] as parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes(dir1);
        }).GetMessage();
        AssertEquals("can't add field [foobar] as parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        Directory dir3 = NewDirectory();
        IndexWriterConfig iwc3 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc3.ParentField = "foobar";
        RandomIndexWriter w3 = new RandomIndexWriter(Random(), dir3, iwc3);
        w3.AddIndexes((SegmentReader)GetOnlyLeafReader(r1));
        w3.AddIndexes(dir1);
        IOUtils.Dispose(r1, dir1, w2, dir2, w3, dir3);
    }

    public virtual void TestIllegalNonParentField()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w1 = new RandomIndexWriter(Random(), dir1, iwc1);
        Document parent = new Document();
        parent.Add(new StringField("foo", "XXX", Field.Store.No));
        w1.AddDocument(parent);
        w1.Dispose();
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.ParentField = "foo";
        RandomIndexWriter w2 = new RandomIndexWriter(Random(), dir2, iwc2);
        IndexReader r1 = DirectoryReader.Open(dir1);
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes((SegmentReader)GetOnlyLeafReader(r1));
        }).GetMessage();
        AssertEquals("can't add [foo] as non parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            w2.AddIndexes(dir1);
        }).GetMessage();
        AssertEquals("can't add [foo] as non parent document field; this IndexWriter is configured with [foo] as parent document field", message);
        IOUtils.Dispose(r1, dir1, w2, dir2);
    }
}

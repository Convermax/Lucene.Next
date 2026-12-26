using Lucene.Codecs.Memory;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Codecs.BlockTerms;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Codecs.PerField;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestPerFieldPostingsFormat2 : LuceneTestCase
{
    private IndexWriter NewWriter(Directory dir, IndexWriterConfig conf)
    {
        LogDocMergePolicy logByteSizeMergePolicy = new LogDocMergePolicy();
        conf.MergePolicy = logByteSizeMergePolicy;
        // make sure we use plain
        conf.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        IndexWriter writer = new IndexWriter(dir, conf);
        return writer;
    }

    private void AddDocs(IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.No));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs2(IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "bbb", Field.Store.No));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs3(IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("content", "ccc", Field.Store.No));
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            writer.AddDocument(doc);
        }
    }

    /*
     * Test that heterogeneous index segments are merge successfully
     */
    public virtual void TestMergeUnusedPerFieldCodec()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwconf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwconf.OpenMode = OpenMode.Create;
        iwconf.Codec = new MockCodec();
        IndexWriter writer = NewWriter(dir, iwconf);
        AddDocs(writer, 10);
        writer.Commit();
        AddDocs3(writer, 10);
        writer.Commit();
        AddDocs2(writer, 10);
        writer.Commit();
        AssertEquals(30, writer.GetDocStats().MaxDoc);
        TestUtil.CheckIndex(dir);
        writer.ForceMerge(1);
        AssertEquals(30, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    /*
     * Test that heterogeneous index segments are merged successfully
     */
    // TODO: not sure this test is that great, we should probably peek inside PerFieldPostingsFormat
    // or something?!
    public virtual void TestChangeCodecAndMerge()
    {
        Directory dir = NewDirectory();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: make new index");
        }

        IndexWriterConfig iwconf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwconf.OpenMode = OpenMode.Create;
        iwconf.Codec = new MockCodec();
        iwconf.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
        // ((LogMergePolicy) iwconf.MergePolicy).setMergeFactor(10);
        IndexWriter writer = NewWriter(dir, iwconf);
        AddDocs(writer, 10);
        writer.Commit();
        AssertQuery(new Term("content", "aaa"), dir, 10);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: addDocs3");
        }

        AddDocs3(writer, 10);
        writer.Commit();
        writer.Dispose();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        Codec codec = iwconf.Codec;
        iwconf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwconf.OpenMode = OpenMode.Append;
        iwconf.Codec = codec;
        // ((LogMergePolicy) iwconf.MergePolicy).setNoCFSRatio(0.0);
        // ((LogMergePolicy) iwconf.MergePolicy).setMergeFactor(10);
        iwconf.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
        // uses standard for field content
        iwconf.Codec = new MockCodec();
        writer = NewWriter(dir, iwconf);
        // swap in new codec for currently written segments
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: add docs w/ Standard codec for content field");
        }

        AddDocs2(writer, 10);
        writer.Commit();
        codec = iwconf.Codec;
        AssertEquals(30, writer.GetDocStats().MaxDoc);
        AssertQuery(new Term("content", "bbb"), dir, 10);
        // //
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: add more docs w/ new codec");
        }

        AddDocs2(writer, 10);
        writer.Commit();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "bbb"), dir, 20);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        AssertEquals(40, writer.GetDocStats().MaxDoc);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now optimize");
        }

        writer.ForceMerge(1);
        AssertEquals(40, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "bbb"), dir, 20);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        dir.Dispose();
    }

    public virtual void AssertQuery(Term t, Directory dir, int num)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: assertQuery " + t);
        }

        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        TopDocs search = searcher.Search(new TermQuery(t), num + 10);
        AssertEquals(num, search.TotalHits.Value);
        reader.Dispose();
    }

    public class MockCodec : AssertingCodec
    {
        internal readonly PostingsFormat luceneDefault = TestUtil.GetDefaultPostingsFormat();
        internal readonly PostingsFormat direct = new DirectPostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if (field.Equals("id"))
            {
                return direct;
            }
            else
            {
                return luceneDefault;
            }
        }
    }

    /*
     * Test per field codec support - adding fields with random codecs
     */
    public virtual void TestStressPerFieldCodec()
    {
        Directory dir = NewDirectory(Random());
        int docsPerRound = 97;
        int numRounds = AtLeast(1);
        for (int i = 0; i < numRounds; i++)
        {
            int num = TestUtil.NextInt(Random(), 30, 60);
            IndexWriterConfig config = NewIndexWriterConfig(Random(), new MockAnalyzer(Random()));
            config.OpenMode = OpenMode.CreateOrAppend;
            IndexWriter writer = NewWriter(dir, config);
            for (int j = 0; j < docsPerRound; j++)
            {
                Document doc = new Document();
                for (int k = 0; k < num; k++)
                {
                    FieldType customType = new FieldType(TextField.TypeNotStored);
                    customType.IsTokenized = Random().NextBoolean();
                    customType.OmitNorms = Random().NextBoolean();
                    Field field = NewField("" + k, TestUtil.RandomRealisticUnicodeString(Random(), 128), customType);
                    doc.Add(field);
                }

                writer.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                writer.ForceMerge(1);
            }

            writer.Commit();
            AssertEquals((i + 1) * docsPerRound, writer.GetDocStats().MaxDoc);
            writer.Dispose();
        }

        dir.Dispose();
    }

    public virtual void TestSameCodecDifferentInstance()
    {
        Codec codec = new AnonymousAssertingCodec();
        DoTestMixedPostings(codec);
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if ("id".Equals(field))
            {
                return new DirectPostingsFormat();
            }
            else if ("date".Equals(field))
            {
                return new DirectPostingsFormat();
            }
            else
            {
                return base.GetPostingsFormatForField(field);
            }
        }
    }

    public virtual void TestSameCodecDifferentParams()
    {
        Codec codec = new AnonymousAssertingCodec1();
        DoTestMixedPostings(codec);
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if ("id".Equals(field))
            {
                return new LuceneVarGapFixedInterval(1);
            }
            else if ("date".Equals(field))
            {
                return new LuceneVarGapFixedInterval(2);
            }
            else
            {
                return base.GetPostingsFormatForField(field);
            }
        }
    }

    private void DoTestMixedPostings(Codec codec)
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Codec = codec;
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        // turn on vectors for the checkindex cross-check
        ft.StoreTermVectors = true;
        ft.StoreTermVectorOffsets = true;
        ft.StoreTermVectorPositions = true;
        Field idField = new Field("id", "", ft);
        Field dateField = new Field("date", "", ft);
        doc.Add(idField);
        doc.Add(dateField);
        for (int i = 0; i < 100; i++)
        {
            idField.SetStringValue(Convert.ToString(Random().NextInt(50)));
            dateField.SetStringValue(Convert.ToString(Random().NextInt(100)));
            iw.AddDocument(doc);
        }

        iw.Dispose();
        // checkindex
        dir.Dispose();
    }

    public virtual void TestMergeCalledOnTwoFormats()
    {
        MergeRecordingPostingsFormatWrapper pf1 = new MergeRecordingPostingsFormatWrapper(TestUtil.GetDefaultPostingsFormat());
        MergeRecordingPostingsFormatWrapper pf2 = new MergeRecordingPostingsFormatWrapper(TestUtil.GetDefaultPostingsFormat());
        IndexWriterConfig iwc = new IndexWriterConfig();
        iwc.Codec = new AnonymousAssertingCodec2(pf1, pf2);
        Directory directory = NewDirectory();
        IndexWriter iwriter = new IndexWriter(directory, iwc);
        Document doc = new Document();
        doc.Add(new StringField("f1", "val1", Field.Store.No));
        doc.Add(new StringField("f2", "val2", Field.Store.Yes));
        doc.Add(new IntPoint("f3", 3)); // Points are not indexed as postings and should not appear in the merge fields
        doc.Add(new StringField("f4", "val4", Field.Store.No));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Document();
        doc.Add(new StringField("f1", "val5", Field.Store.No));
        doc.Add(new StringField("f2", "val6", Field.Store.Yes));
        doc.Add(new IntPoint("f3", 7));
        doc.Add(new StringField("f4", "val8", Field.Store.No));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1, true);
        iwriter.Dispose();
        AssertEquals(1, pf1.nbMergeCalls);
        AssertEquals(new HashSet<string>(Arrays.AsList("f1", "f2")), new HashSet<string>(pf1.fieldNames));
        AssertEquals(1, pf2.nbMergeCalls);
        AssertEquals(Collections.SingletonList("f4"), pf2.fieldNames);
        directory.Dispose();
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
        private MergeRecordingPostingsFormatWrapper pf1;
        private MergeRecordingPostingsFormatWrapper pf2;

        public AnonymousAssertingCodec2(MergeRecordingPostingsFormatWrapper pf1, MergeRecordingPostingsFormatWrapper pf2)
        {
            this.pf1 = pf1;
            this.pf2 = pf2;
        }

        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            switch (field)
            {
                case "f1":
                case "f2":
                    return pf1;
                case "f3":
                case "f4":
                    return pf2;
                default:
                    return base.GetPostingsFormatForField(field);
            }
        }
    }

    private sealed class MergeRecordingPostingsFormatWrapper : PostingsFormat
    {
        private readonly PostingsFormat @delegate;
        internal readonly IList<string> fieldNames = new List<string>();
        internal int nbMergeCalls = 0;
        internal MergeRecordingPostingsFormatWrapper(PostingsFormat @delegate) : base(@delegate.Name)
        {
            this.@delegate = @delegate;
        }

        public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
        {
            FieldsConsumer consumer = @delegate.GetFieldsConsumer(state);
            return new AnonymousFieldsConsumer(this, consumer);
        }

        private sealed class AnonymousFieldsConsumer : FieldsConsumer
        {
            public override void Write(Fields fields, NormsProducer norms)
            {
                consumer.Write(fields, norms);
            }

            public override void Merge(MergeState mergeState, NormsProducer norms)
            {
                this.pclass.nbMergeCalls++;
                foreach (FieldInfo fi in mergeState.MergeFieldInfos)
                {
                    this.pclass.fieldNames.Add(fi.Name);
                }

                consumer.Merge(mergeState, norms);
            }

            public override void Dispose()
            {
                consumer.Dispose();
            }

            private readonly MergeRecordingPostingsFormatWrapper pclass;
            private readonly FieldsConsumer consumer;
            public AnonymousFieldsConsumer(MergeRecordingPostingsFormatWrapper pclass, FieldsConsumer consumer)
            {
                this.pclass = pclass;
                this.consumer = consumer;
            }
        }

        public override FieldsProducer GetFieldsProducer(SegmentReadState state)
        {
            return @delegate.GetFieldsProducer(state);
        }
    }
}

using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Memory;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Codecs.Blockterms;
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

namespace Org.Apache.Lucene.Codecs.Perfield;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestPerFieldPostingsFormat2 : LuceneTestCase
{
    private Org.Apache.Lucene.Index.IndexWriter NewWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf)
    {
        LogDocMergePolicy logByteSizeMergePolicy = new LogDocMergePolicy();
        // make sure we use plain
        logByteSizeMergePolicy.SetNoCFSRatio(0.0);
        // files
        conf.SetMergePolicy(logByteSizeMergePolicy);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        return writer;
    }

    private void AddDocs(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "aaa", Field.Store.NO));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs2(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "bbb", Field.Store.NO));
            writer.AddDocument(doc);
        }
    }

    private void AddDocs3(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("content", "ccc", Field.Store.NO));
            doc.Add(NewStringField("id", "" + i, Field.Store.YES));
            writer.AddDocument(doc);
        }
    }

    /*
     * Test that heterogeneous index segments are merge successfully
     */
    public virtual void TestMergeUnusedPerFieldCodec()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwconf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetCodec(new MockCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, iwconf);
        AddDocs(writer, 10);
        writer.Commit();
        AddDocs3(writer, 10);
        writer.Commit();
        AddDocs2(writer, 10);
        writer.Commit();
        AssertEquals(30, writer.GetDocStats().maxDoc);
        TestUtil.CheckIndex(dir);
        writer.ForceMerge(1);
        AssertEquals(30, writer.GetDocStats().maxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    /*
     * Test that heterogeneous index segments are merged sucessfully
     */
    // TODO: not sure this test is that great, we should probably peek inside PerFieldPostingsFormat
    // or something?!
    public virtual void TestChangeCodecAndMerge()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        if (VERBOSE)
        {
            System.@out.Println("TEST: make new index");
        }

        Org.Apache.Lucene.Index.IndexWriterConfig iwconf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetCodec(new MockCodec());
        iwconf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        // ((LogMergePolicy) iwconf.getMergePolicy()).setMergeFactor(10);
        Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, iwconf);
        AddDocs(writer, 10);
        writer.Commit();
        AssertQuery(new Term("content", "aaa"), dir, 10);
        if (VERBOSE)
        {
            System.@out.Println("TEST: addDocs3");
        }

        AddDocs3(writer, 10);
        writer.Commit();
        writer.Dispose();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        Codec codec = iwconf.GetCodec();
        iwconf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetCodec(codec);
        // ((LogMergePolicy) iwconf.getMergePolicy()).setNoCFSRatio(0.0);
        // ((LogMergePolicy) iwconf.getMergePolicy()).setMergeFactor(10);
        iwconf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        // uses standard for field content
        iwconf.SetCodec(new MockCodec());
        writer = NewWriter(dir, iwconf);
        // swap in new codec for currently written segments
        if (VERBOSE)
        {
            System.@out.Println("TEST: add docs w/ Standard codec for content field");
        }

        AddDocs2(writer, 10);
        writer.Commit();
        codec = iwconf.GetCodec();
        AssertEquals(30, writer.GetDocStats().maxDoc);
        AssertQuery(new Term("content", "bbb"), dir, 10);
        // //
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        if (VERBOSE)
        {
            System.@out.Println("TEST: add more docs w/ new codec");
        }

        AddDocs2(writer, 10);
        writer.Commit();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "bbb"), dir, 20);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        AssertEquals(40, writer.GetDocStats().maxDoc);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now optimize");
        }

        writer.ForceMerge(1);
        AssertEquals(40, writer.GetDocStats().maxDoc);
        writer.Dispose();
        AssertQuery(new Term("content", "ccc"), dir, 10);
        AssertQuery(new Term("content", "bbb"), dir, 20);
        AssertQuery(new Term("content", "aaa"), dir, 10);
        dir.Dispose();
    }

    public virtual void AssertQuery(Term t, Org.Apache.Lucene.Store.Directory dir, int num)
    {
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: assertQuery " + t);
        }

        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        TopDocs search = searcher.Search(new TermQuery(t), num + 10);
        AssertEquals(num, search.totalHits.Value());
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory(Random());
        int docsPerRound = 97;
        int numRounds = AtLeast(1);
        for (int i = 0; i < numRounds; i++)
        {
            int num = TestUtil.NextInt(Random(), 30, 60);
            Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(Random(), new MockAnalyzer(Random()));
            config.SetOpenMode(OpenMode.CREATE_OR_APPEND);
            Org.Apache.Lucene.Index.IndexWriter writer = NewWriter(dir, config);
            for (int j = 0; j < docsPerRound; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                for (int k = 0; k < num; k++)
                {
                    FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
                    customType.SetTokenized(Random().NextBoolean());
                    customType.SetOmitNorms(Random().NextBoolean());
                    Org.Apache.Lucene.Document.Field field = NewField("" + k, TestUtil.RandomRealisticUnicodeString(Random(), 128), customType);
                    doc.Add(field);
                }

                writer.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                writer.ForceMerge(1);
            }

            writer.Commit();
            AssertEquals((i + 1) * docsPerRound, writer.GetDocStats().maxDoc);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(codec);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        // turn on vectors for the checkindex cross-check
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorOffsets(true);
        ft.SetStoreTermVectorPositions(true);
        Org.Apache.Lucene.Document.Field idField = new Org.Apache.Lucene.Document.Field("id", "", ft);
        Org.Apache.Lucene.Document.Field dateField = new Org.Apache.Lucene.Document.Field("date", "", ft);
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
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new AnonymousAssertingCodec2());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f1", "val1", Field.Store.NO));
        doc.Add(new StringField("f2", "val2", Field.Store.YES));
        doc.Add(new IntPoint("f3", 3)); // Points are not indexed as postings and should not appear in the merge fields
        doc.Add(new StringField("f4", "val4", Field.Store.NO));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("f1", "val5", Field.Store.NO));
        doc.Add(new StringField("f2", "val6", Field.Store.YES));
        doc.Add(new IntPoint("f3", 7));
        doc.Add(new StringField("f4", "val8", Field.Store.NO));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1, true);
        iwriter.Dispose();
        AssertEquals(1, pf1.nbMergeCalls);
        AssertEquals(new HashSet(Arrays.AsList("f1", "f2")), new HashSet(pf1.fieldNames));
        AssertEquals(1, pf2.nbMergeCalls);
        AssertEquals(Collections.SingletonList("f4"), pf2.fieldNames);
        directory.Dispose();
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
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
                    break;
            }
        }
    }

    private sealed class MergeRecordingPostingsFormatWrapper : PostingsFormat
    {
        private readonly PostingsFormat @delegate;
        internal readonly IList<string> fieldNames = new List();
        internal int nbMergeCalls = 0;
        internal MergeRecordingPostingsFormatWrapper(PostingsFormat @delegate) : base(@delegate.GetName())
        {
            this.@delegate = @delegate;
        }

        public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
        {
            FieldsConsumer consumer = @delegate.FieldsConsumer(state);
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
                foreach (FieldInfo fi in mergeState.mergeFieldInfos)
                {
                    this.pclass.fieldNames.Add(fi.name);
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

        public override FieldsProducer FieldsProducer(SegmentReadState state)
        {
            return @delegate.FieldsProducer(state);
        }
    }
}
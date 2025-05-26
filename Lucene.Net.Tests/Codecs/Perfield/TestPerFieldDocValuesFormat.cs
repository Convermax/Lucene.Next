using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Perfield;
public class TestPerFieldDocValuesFormat : BaseDocValuesFormatTestCase
{
    private Codec codec;
    public override void SetUp()
    {
        codec = new RandomCodec(new Random(Random().NextLong()), Collections.EmptySet());
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    protected override bool CodecAcceptsHugeBinaryValues(string field)
    {
        return TestUtil.FieldSupportsHugeBinaryDocValues(field);
    }

    // just a simple trivial test
    // TODO: we should come up with a test that somehow checks that segment suffix
    // is respected by all codec apis (not just docvalues and postings)
    public virtual void TestTwoFieldsTwoFormats()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        // we don't use RandomIndexWriter because it might add more docvalues than we expect !!!!1
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        DocValuesFormat fast = TestUtil.GetDefaultDocValuesFormat();
        DocValuesFormat slow = DocValuesFormat.ForName("Asserting");
        iwc.SetCodec(new AnonymousAssertingCodec());
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm" + "longtermlongtermlongtermlongtermlongtermlongtermlong" + "termlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 5));
        doc.Add(new BinaryDocValuesField("dv2", new BytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        // read-only=true
        IndexReader ireader = DirectoryReader.Open(directory);
        IndexSearcher isearcher = NewSearcher(ireader);
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.Value());
        StoredFields storedFields = isearcher.StoredFields();
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int hitDocID = hits.scoreDocs[i].doc;
            Org.Apache.Lucene.Document.Document hitDoc = storedFields.Document(hitDocID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (!(ireader.Leaves().Count == 1))
                Debug.Fail("ireader.Leaves().Count==1");
            NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv1");
            AssertEquals(hitDocID, dv.Advance(hitDocID));
            AssertEquals(5, dv.LongValue());
            BinaryDocValues dv2 = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv2");
            AssertEquals(hitDocID, dv2.Advance(hitDocID));
            BytesRef term = dv2.BinaryValue();
            AssertEquals(new BytesRef("hello world"), term);
        }

        ireader.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            if ("dv1".Equals(field))
            {
                return fast;
            }
            else
            {
                return slow;
            }
        }
    }

    public virtual void TestMergeCalledOnTwoFormats()
    {
        MergeRecordingDocValueFormatWrapper dvf1 = new MergeRecordingDocValueFormatWrapper(TestUtil.GetDefaultDocValuesFormat());
        MergeRecordingDocValueFormatWrapper dvf2 = new MergeRecordingDocValueFormatWrapper(TestUtil.GetDefaultDocValuesFormat());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new AnonymousAssertingCodec1());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv1", 5));
        doc.Add(new NumericDocValuesField("dv2", 42));
        doc.Add(new BinaryDocValuesField("dv3", new BytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv1", 8));
        doc.Add(new NumericDocValuesField("dv2", 45));
        doc.Add(new BinaryDocValuesField("dv3", new BytesRef("goodbye world")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1, true);
        iwriter.Dispose();
        AssertEquals(1, dvf1.nbMergeCalls);
        AssertEquals(new HashSet(Arrays.AsList("dv1", "dv2")), new HashSet(dvf1.fieldNames));
        AssertEquals(1, dvf2.nbMergeCalls);
        AssertEquals(Collections.SingletonList("dv3"), dvf2.fieldNames);
        directory.Dispose();
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            switch (field)
            {
                case "dv1":
                case "dv2":
                    return dvf1;
                case "dv3":
                    return dvf2;
                default:
                    return base.GetDocValuesFormatForField(field);
                    break;
            }
        }
    }

    public virtual void TestDocValuesMergeWithIndexedFields()
    {
        MergeRecordingDocValueFormatWrapper docValuesFormat = new MergeRecordingDocValueFormatWrapper(TestUtil.GetDefaultDocValuesFormat());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new AnonymousAssertingCodec2());
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iwriter = new Org.Apache.Lucene.Index.IndexWriter(directory, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv1", 5));
        doc.Add(new TextField("normalField", "not a doc value", Field.Store.NO));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("anotherField", "again no doc values here", Field.Store.NO));
        doc.Add(new TextField("normalField", "my document without doc values", Field.Store.NO));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1, true);
        iwriter.Dispose();
        // "normalField" and "anotherField" are ignored when merging doc values.
        AssertEquals(1, docValuesFormat.nbMergeCalls);
        AssertEquals(Collections.SingletonList("dv1"), docValuesFormat.fieldNames);
        directory.Dispose();
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return docValuesFormat;
        }
    }

    private sealed class MergeRecordingDocValueFormatWrapper : DocValuesFormat
    {
        private readonly DocValuesFormat @delegate;
        internal readonly IList<string> fieldNames = new List();
        internal volatile int nbMergeCalls = 0;
        internal MergeRecordingDocValueFormatWrapper(DocValuesFormat @delegate) : base(@delegate.GetName())
        {
            this.@delegate = @delegate;
        }

        public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
        {
            DocValuesConsumer consumer = @delegate.FieldsConsumer(state);
            return new AnonymousDocValuesConsumer(this, consumer);
        }

        private sealed class AnonymousDocValuesConsumer : DocValuesConsumer
        {
            public override void AddNumericField(FieldInfo field, DocValuesProducer values)
            {
                consumer.AddNumericField(field, values);
            }

            public override void AddBinaryField(FieldInfo field, DocValuesProducer values)
            {
                consumer.AddBinaryField(field, values);
            }

            public override void AddSortedField(FieldInfo field, DocValuesProducer values)
            {
                consumer.AddSortedField(field, values);
            }

            public override void AddSortedNumericField(FieldInfo field, DocValuesProducer values)
            {
                consumer.AddSortedNumericField(field, values);
            }

            public override void AddSortedSetField(FieldInfo field, DocValuesProducer values)
            {
                consumer.AddSortedSetField(field, values);
            }

            public override void Merge(MergeState mergeState)
            {
                this.pclass.nbMergeCalls++;
                foreach (FieldInfo fi in mergeState.mergeFieldInfos)
                {
                    this.pclass.fieldNames.Add(fi.name);
                }

                consumer.Merge(mergeState);
            }

            public override void Dispose()
            {
                consumer.Dispose();
            }

            private readonly MergeRecordingDocValueFormatWrapper pclass;
            private readonly DocValuesConsumer consumer;
            public AnonymousDocValuesConsumer(MergeRecordingDocValueFormatWrapper pclass, DocValuesConsumer consumer)
            {
                this.pclass = pclass;
                this.consumer = consumer;
            }
        }

        public override DocValuesProducer FieldsProducer(SegmentReadState state)
        {
            return @delegate.FieldsProducer(state);
        }
    }
}
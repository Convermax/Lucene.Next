using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Index;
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
using static System.MatcherAssert.Matchers;

namespace Lucene.Codecs.Perfield;
public class TestPerFieldKnnVectorsFormat : BaseKnnVectorsFormatTestCase
{
    private Codec codec;
    public override void SetUp()
    {
        codec = new RandomCodec(new Random(Random().NextInt()), Collections.EmptySet<string>());
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestMissingFieldReturnsNoResults()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetCodec(new AnonymousAssertingCodec());
            using (Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(directory, iwc))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("id", "1", Field.Store.YES));
                iwriter.AddDocument(doc);
            }

            using (IndexReader ireader = DirectoryReader.Open(directory))
            {
                LeafReader reader = ireader.Leaves()[0].Reader();
                TopDocs hits = reader.SearchNearestVectors("missing_field", new float[] { 1, 2, 3 }, 10, AcceptDocs.FromLiveDocs(reader.GetLiveDocs(), reader.MaxDoc()), int.MaxValue);
                AssertEquals(0, hits.scoreDocs.Length);
                hits = reader.SearchNearestVectors("id", new float[] { 1, 2, 3 }, 10, AcceptDocs.FromLiveDocs(reader.GetLiveDocs(), reader.MaxDoc()), int.MaxValue);
                AssertEquals(0, hits.scoreDocs.Length);
            }
        }
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return TestUtil.GetDefaultKnnVectorsFormat();
        }
    }

    public virtual void TestTwoFieldsTwoFormats()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            // we don't use RandomIndexWriter because it might add more values than we expect !!!!1
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            WriteRecordingKnnVectorsFormat format1 = new WriteRecordingKnnVectorsFormat(TestUtil.GetDefaultKnnVectorsFormat());
            WriteRecordingKnnVectorsFormat format2 = new WriteRecordingKnnVectorsFormat(TestUtil.GetDefaultKnnVectorsFormat());
            iwc.SetCodec(new AnonymousAssertingCodec1(format1, format2));
            using (Lucene.Index.IndexWriter iwriter = new Lucene.Index.IndexWriter(directory, iwc))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("id", "1", Field.Store.YES));
                doc.Add(new KnnFloatVectorField("field1", new float[] { 1, 2, 3 }));
                iwriter.AddDocument(doc);
                doc.Clear();
                doc.Add(NewTextField("id", "2", Field.Store.YES));
                doc.Add(new KnnFloatVectorField("field2", new float[] { 4, 5, 6 }));
                iwriter.AddDocument(doc);
            }

            // Check that each format was used to write the expected field
            MatcherAssert.AssertThat(format1.fieldsWritten, EqualTo(Set.Of("field1")));
            MatcherAssert.AssertThat(format2.fieldsWritten, EqualTo(Set.Of("field2")));
            // Double-check the vectors were written
            using (IndexReader ireader = DirectoryReader.Open(directory))
            {
                LeafReader reader = ireader.Leaves()[0].Reader();
                TopDocs hits1 = reader.SearchNearestVectors("field1", new float[] { 1, 2, 3 }, 10, AcceptDocs.FromLiveDocs(reader.GetLiveDocs(), reader.MaxDoc()), int.MaxValue);
                AssertEquals(1, hits1.scoreDocs.Length);
                TopDocs hits2 = reader.SearchNearestVectors("field2", new float[] { 1, 2, 3 }, 10, AcceptDocs.FromLiveDocs(reader.GetLiveDocs(), reader.MaxDoc()), int.MaxValue);
                AssertEquals(1, hits2.scoreDocs.Length);
            }
        }
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        private WriteRecordingKnnVectorsFormat format1;
        private WriteRecordingKnnVectorsFormat format2;

        public AnonymousAssertingCodec1(WriteRecordingKnnVectorsFormat format1, WriteRecordingKnnVectorsFormat format2)
        {
            this.format1 = format1;
            this.format2 = format2;
        }

        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            if ("field1".Equals(field))
            {
                return format1;
            }
            else
            {
                return format2;
            }
        }
    }

    public virtual void TestMergeUsesNewFormat()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig initialConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
            initialConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(directory, initialConfig))
            {
                for (int i = 0; i < 3; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewTextField("id", "1", Field.Store.YES));
                    doc.Add(new KnnFloatVectorField("field1", new float[] { 1, 2, 3 }));
                    doc.Add(new KnnFloatVectorField("field2", new float[] { 1, 2, 3 }));
                    iw.AddDocument(doc);
                    iw.Commit();
                }
            }

            Lucene.Index.IndexWriterConfig newConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
            WriteRecordingKnnVectorsFormat format1 = new WriteRecordingKnnVectorsFormat(TestUtil.GetDefaultKnnVectorsFormat());
            WriteRecordingKnnVectorsFormat format2 = new WriteRecordingKnnVectorsFormat(TestUtil.GetDefaultKnnVectorsFormat());
            newConfig.SetCodec(new AnonymousAssertingCodec2(format1, format2));
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(directory, newConfig))
            {
                iw.ForceMerge(1);
            }

            // Check that the new format was used while merging
            MatcherAssert.AssertThat(format1.fieldsWritten, Contains("field1"));
            MatcherAssert.AssertThat(format2.fieldsWritten, Contains("field2"));
        }
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
        private WriteRecordingKnnVectorsFormat format1;
        private WriteRecordingKnnVectorsFormat format2;

        public AnonymousAssertingCodec2(WriteRecordingKnnVectorsFormat format1, WriteRecordingKnnVectorsFormat format2)
        {
            this.format1 = format1;
            this.format2 = format2;
        }

        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            if ("field1".Equals(field))
            {
                return format1;
            }
            else
            {
                return format2;
            }
        }
    }

    public virtual void TestMaxDimensionsPerFieldFormat()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            KnnVectorsFormat format1 = new KnnVectorsFormatMaxDims32(new Lucene99HnswVectorsFormat(16, 100));
            KnnVectorsFormat format2 = new Lucene99HnswVectorsFormat(16, 100);
            iwc.SetCodec(new AnonymousAssertingCodec3(format1, format2));
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc))
            {
                Lucene.Document.Document doc1 = new Lucene.Document.Document();
                doc1.Add(new KnnFloatVectorField("field1", new float[33]));
                Exception exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc1)));
                AssertTrue(exc.GetMessage().Contains("vector's dimensions must be <= [32]"));
                Lucene.Document.Document doc2 = new Lucene.Document.Document();
                doc2.Add(new KnnFloatVectorField("field1", new float[32]));
                doc2.Add(new KnnFloatVectorField("field2", new float[33]));
                writer.AddDocument(doc2);
            }

            // Check that the vectors were written
            using (IndexReader reader = DirectoryReader.Open(directory))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query query1 = new KnnFloatVectorQuery("field1", new float[32], 10);
                TopDocs topDocs1 = searcher.Search(query1, 1);
                AssertEquals(1, topDocs1.scoreDocs.Length);
                Query query2 = new KnnFloatVectorQuery("field2", new float[33], 10);
                TopDocs topDocs2 = searcher.Search(query2, 1);
                AssertEquals(1, topDocs2.scoreDocs.Length);
            }
        }
    }

    private sealed class AnonymousAssertingCodec3 : AssertingCodec
    {
        private KnnVectorsFormat format1;
        private KnnVectorsFormat format2;

        public AnonymousAssertingCodec3(KnnVectorsFormat format1, KnnVectorsFormat format2)
        {
            this.format1 = format1;
            this.format2 = format2;
        }

        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            if ("field1".Equals(field))
            {
                return format1;
            }
            else
            {
                return format2;
            }
        }
    }

    private class WriteRecordingKnnVectorsFormat : KnnVectorsFormat
    {
        private readonly KnnVectorsFormat @delegate;
        internal readonly HashSet<string> fieldsWritten;
        public WriteRecordingKnnVectorsFormat(KnnVectorsFormat @delegate) : base(@delegate.GetName())
        {
            this.@delegate = @delegate;
            this.fieldsWritten = new HashSet<string>();
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            KnnVectorsWriter writer = @delegate.FieldsWriter(state);
            return new AnonymousKnnVectorsWriter(this, writer);
        }

        private sealed class AnonymousKnnVectorsWriter : KnnVectorsWriter
        {
            public override KnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
            {
                this.pclass.fieldsWritten.Add(fieldInfo.name);
                return writer.AddField(fieldInfo);
            }

            public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
            {
                writer.Flush(maxDoc, sortMap);
            }

            public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
            {
                this.pclass.fieldsWritten.Add(fieldInfo.name);
                return writer.MergeOneField(fieldInfo, mergeState);
            }

            public override void Finish()
            {
                writer.Finish();
            }

            public override void Dispose()
            {
                writer.Dispose();
            }

            public override long RamBytesUsed()
            {
                return writer.RamBytesUsed();
            }

            private readonly WriteRecordingKnnVectorsFormat pclass;
            private readonly KnnVectorsWriter writer;
            public AnonymousKnnVectorsWriter(WriteRecordingKnnVectorsFormat pclass, KnnVectorsWriter writer)
            {
                this.pclass = pclass;
                this.writer = writer;
            }
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return @delegate.FieldsReader(state);
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return KnnVectorsFormat.DEFAULT_MAX_DIMENSIONS;
        }
    }

    private class KnnVectorsFormatMaxDims32 : KnnVectorsFormat
    {
        private readonly KnnVectorsFormat @delegate;
        public KnnVectorsFormatMaxDims32(KnnVectorsFormat @delegate) : base(@delegate.GetName())
        {
            this.@delegate = @delegate;
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return @delegate.FieldsWriter(state);
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return @delegate.FieldsReader(state);
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return 32;
        }
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}
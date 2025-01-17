using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestFieldsReader : LuceneTestCase
{
    private static Lucene.Store.Directory dir;
    private static Lucene.Document.Document testDoc;
    private static FieldInfos.Builder fieldInfos = null;
    [BeforeClass]
    public static void BeforeClass()
    {
        testDoc = new Lucene.Document.Document();
        fieldInfos = new FieldInfos.Builder(new FieldInfos.FieldNumbers(null, null));
        DocHelper.SetupDoc(testDoc);
        foreach (IndexableField field in testDoc.GetFields())
        {
            IndexableFieldType ift = field.FieldType();
            fieldInfos.Add(new FieldInfo(field.Name(), -1, false, ift.OmitNorms(), false, ift.IndexOptions(), ift.DocValuesType(), ift.DocValuesSkipIndexType(), -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false));
        }

        dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        writer.AddDocument(testDoc);
        writer.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        dir.Dispose();
        dir = null;
        fieldInfos = null;
        testDoc = null;
    }

    public virtual void Test()
    {
        AssertTrue(dir != null);
        AssertTrue(fieldInfos != null);
        IndexReader reader = DirectoryReader.Open(dir);
        Lucene.Document.Document doc = reader.StoredFields().Document(0);
        AssertTrue(doc != null);
        AssertTrue(doc.GetField(DocHelper.TEXT_FIELD_1_KEY) != null);
        Lucene.Document.Field field = (Lucene.Document.Field)(doc.GetField(DocHelper.TEXT_FIELD_2_KEY));
        AssertTrue(field != null);
        AssertTrue(field.FieldType().StoreTermVectors());
        AssertFalse(field.FieldType().OmitNorms());
        AssertTrue(field.FieldType().IndexOptions() == IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        field = (Lucene.Document.Field)(doc.GetField(DocHelper.TEXT_FIELD_3_KEY));
        AssertTrue(field != null);
        AssertFalse(field.FieldType().StoreTermVectors());
        AssertTrue(field.FieldType().OmitNorms());
        AssertTrue(field.FieldType().IndexOptions() == IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        field = (Lucene.Document.Field)(doc.GetField(DocHelper.NO_TF_KEY));
        AssertTrue(field != null);
        AssertFalse(field.FieldType().StoreTermVectors());
        AssertFalse(field.FieldType().OmitNorms());
        AssertTrue(field.FieldType().IndexOptions() == IndexOptions.DOCS);
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor(DocHelper.TEXT_FIELD_3_KEY);
        reader.StoredFields().Document(0, visitor);
        IList<IndexableField> fields = visitor.GetDocument().GetFields();
        AssertEquals(1, fields.Count);
        AssertEquals(DocHelper.TEXT_FIELD_3_KEY, fields[0].Name());
        reader.Dispose();
    }

    public class FaultyFSDirectory : FilterDirectory
    {
        internal AtomicBoolean doFail = new AtomicBoolean();
        public FaultyFSDirectory(Lucene.Store.Directory fsDir) : base(fsDir)
        {
        }

        public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
        {
            return new FaultyIndexInput(doFail, @in.OpenInput(name, context));
        }

        public virtual void StartFailing()
        {
            doFail.Set(true);
        }
    }

    private class FaultyIndexInput : BufferedIndexInput
    {
        private readonly AtomicBoolean doFail;
        internal IndexInput @delegate;
        internal int count;
        public FaultyIndexInput(AtomicBoolean doFail, IndexInput @delegate) : base("FaultyIndexInput(" + @delegate + ")", BufferedIndexInput.BUFFER_SIZE)
        {
            this.@delegate = @delegate;
            this.doFail = doFail;
        }

        private void SimOutage()
        {
            if (doFail.Get() && count++ % 2 == 1)
            {
                throw new System.IO.IOException("Simulated network outage");
            }
        }

        protected override void ReadInternal(ByteBuffer b)
        {
            SimOutage();
            @delegate.Seek(GetFilePointer());
            @delegate.ReadBytes(b.Array, b.Position, b.Remaining);
            b.Position = (b.Limit);
        }

        protected override void SeekInternal(long pos)
        {
        }

        public override long Length()
        {
            return @delegate.Length();
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override FaultyIndexInput Clone()
        {
            FaultyIndexInput i = new FaultyIndexInput(doFail, @delegate.Clone());
            // seek the clone to our current position
            try
            {
                i.Seek(GetFilePointer());
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }

            return i;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            IndexInput slice = @delegate.Slice(sliceDescription, offset, length);
            return new FaultyIndexInput(doFail, slice);
        }
    }

    // LUCENE-1262
    public virtual void TestExceptions()
    {
        System.IO.DirectoryInfo indexDir = CreateTempDir("testfieldswriterexceptions");
        Lucene.Store.Directory fsDir = NewFSDirectory(indexDir);
        FaultyFSDirectory dir = new FaultyFSDirectory(fsDir);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 2; i++)
            writer.AddDocument(testDoc);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        dir.StartFailing();
        bool exc = false;
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < 2; i++)
        {
            try
            {
                storedFields.Document(i);
            }
            catch (System.IO.IOException _)
            {
                // expected
                exc = true;
            }

            try
            {
                storedFields.Document(i);
            }
            catch (System.IO.IOException _)
            {
                // expected
                exc = true;
            }
        }

        AssertTrue(exc);
        reader.Dispose();
        dir.Dispose();
    }
}
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestTermVectors : LuceneTestCase
{
    private Org.Apache.Lucene.Index.IndexWriter CreateWriter(Org.Apache.Lucene.Store.Directory dir)
    {
        return new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
    }

    private void CreateDir(Org.Apache.Lucene.Store.Directory dir)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = CreateWriter(dir);
        writer.AddDocument(CreateDoc());
        writer.Dispose();
    }

    private Org.Apache.Lucene.Document.Document CreateDoc()
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_STORED);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorOffsets(true);
        ft.SetStoreTermVectorPositions(true);
        doc.Add(NewField("c", "aaa", ft));
        return doc;
    }

    private void VerifyIndex(Org.Apache.Lucene.Store.Directory dir)
    {
        IndexReader r = DirectoryReader.Open(dir);
        TermVectors termVectors = r.TermVectors();
        int numDocs = r.NumDocs();
        for (int i = 0; i < numDocs; i++)
        {
            AssertNotNull("term vectors should not have been null for document " + i, termVectors[i].Terms("c"));
        }

        r.Dispose();
    }

    public virtual void TestFullMergeAddDocs()
    {
        Org.Apache.Lucene.Store.Directory target = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = CreateWriter(target);
        // with maxBufferedDocs=2, this results in two segments, so that forceMerge
        // actually does something.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(CreateDoc());
        }

        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        target.Dispose();
    }

    public virtual void TestFullMergeAddIndexesDir()
    {
        Org.Apache.Lucene.Store.Directory[] input = new Org.Apache.Lucene.Store.Directory[]
        {
            NewDirectory(),
            NewDirectory()
        };
        Org.Apache.Lucene.Store.Directory target = NewDirectory();
        foreach (Org.Apache.Lucene.Store.Directory dir in input)
        {
            CreateDir(dir);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = CreateWriter(target);
        writer.AddIndexes(input);
        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        IOUtils.Dispose(target, input[0], input[1]);
    }

    public virtual void TestFullMergeAddIndexesReader()
    {
        Org.Apache.Lucene.Store.Directory[] input = new Org.Apache.Lucene.Store.Directory[]
        {
            NewDirectory(),
            NewDirectory()
        };
        Org.Apache.Lucene.Store.Directory target = NewDirectory();
        foreach (Org.Apache.Lucene.Store.Directory dir in input)
        {
            CreateDir(dir);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = CreateWriter(target);
        foreach (Org.Apache.Lucene.Store.Directory dir in input)
        {
            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
            TestUtil.AddIndexesSlowly(writer, r);
            r.Dispose();
        }

        writer.ForceMerge(1);
        writer.Dispose();
        VerifyIndex(target);
        IOUtils.Dispose(target, input[0], input[1]);
    }

    /// <summary>
    /// Assert that a merged segment has payloads set up in fieldInfo, if at least 1 segment has
    /// payloads for this field.
    /// </summary>
    public virtual void TestMergeWithPayloads()
    {
        FieldType ft1 = new FieldType(TextField.TYPE_NOT_STORED);
        ft1.SetStoreTermVectors(true);
        ft1.SetStoreTermVectorOffsets(true);
        ft1.SetStoreTermVectorPositions(true);
        ft1.SetStoreTermVectorPayloads(true);
        ft1.Freeze();
        int numDocsInSegment = 10;
        foreach (bool hasPayloads in new bool[]
        {
            false,
            true
        }

        )
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(numDocsInSegment);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
            TokenStreamGenerator tkg1 = new TokenStreamGenerator(hasPayloads);
            TokenStreamGenerator tkg2 = new TokenStreamGenerator(!hasPayloads);
            // create one segment with payloads, and another without payloads
            for (int i = 0; i < numDocsInSegment; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new Org.Apache.Lucene.Document.Field("c", tkg1.NewTokenStream(), ft1));
                writer.AddDocument(doc);
            }

            for (int i = 0; i < numDocsInSegment; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new Org.Apache.Lucene.Document.Field("c", tkg2.NewTokenStream(), ft1));
                writer.AddDocument(doc);
            }

            IndexReader reader1 = DirectoryReader.Open(writer);
            AssertEquals(2, reader1.Leaves().Count);
            AssertEquals(hasPayloads, reader1.Leaves()[0].Reader().GetFieldInfos().FieldInfo("c").HasPayloads());
            AssertNotEquals(hasPayloads, reader1.Leaves()[1].Reader().GetFieldInfos().FieldInfo("c").HasPayloads());
            writer.ForceMerge(1);
            IndexReader reader2 = DirectoryReader.Open(writer);
            AssertEquals(1, reader2.Leaves().Count);
            // assert that in the merged segments payloads set up for the field
            AssertTrue(reader2.Leaves()[0].Reader().GetFieldInfos().FieldInfo("c").HasPayloads());
            IOUtils.Dispose(writer, reader1, reader2, dir);
        }
    }

    /// <summary>
    /// A generator for token streams with optional null payloads
    /// </summary>
    private class TokenStreamGenerator
    {
        private readonly string[] terms;
        private readonly BytesRef[] termBytes;
        private readonly bool hasPayloads;
        public TokenStreamGenerator(bool hasPayloads)
        {
            this.hasPayloads = hasPayloads;
            int termsCount = 10;
            terms = new string[termsCount];
            termBytes = new BytesRef[termsCount];
            for (int i = 0; i < termsCount; ++i)
            {
                terms[i] = TestUtil.RandomRealisticUnicodeString(Random());
                termBytes[i] = new BytesRef(terms[i]);
            }
        }

        public virtual TokenStream NewTokenStream()
        {
            return new OptionalNullPayloadTokenStream(TestUtil.NextInt(Random(), 1, 5), terms, termBytes);
        }

        private class OptionalNullPayloadTokenStream : BaseTermVectorsFormatTestCase.RandomTokenStream
        {
            public OptionalNullPayloadTokenStream(int len, string[] sampleTerms, BytesRef[] sampleTermBytes) : base(len, sampleTerms, sampleTermBytes)
            {
            }

            protected override BytesRef RandomPayload()
            {
                if (this.pclass.hasPayloads == false)
                {
                    return null;
                }

                int len = RandomIntBetween(1, 5);
                BytesRef payload = new BytesRef(len);
                Random().NextBytes(payload.bytes);
                payload.length = len;
                return payload;
            }

            private readonly TokenStreamGenerator pclass;
        }
    }
}
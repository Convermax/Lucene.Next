using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestManyFields : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TYPE_NOT_STORED);
    public virtual void TestManyFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10));
        for (int j = 0; j < 100; j++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("a" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("b" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("c" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("d" + j, "aaa", storedTextType));
            doc.Add(NewField("e" + j, "aaa", storedTextType));
            doc.Add(NewField("f" + j, "aaa", storedTextType));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(100, reader.MaxDoc());
        AssertEquals(100, reader.NumDocs());
        for (int j = 0; j < 100; j++)
        {
            AssertEquals(1, reader.DocFreq(new Term("a" + j, "aaa" + j)));
            AssertEquals(1, reader.DocFreq(new Term("b" + j, "aaa" + j)));
            AssertEquals(1, reader.DocFreq(new Term("c" + j, "aaa" + j)));
            AssertEquals(1, reader.DocFreq(new Term("d" + j, "aaa")));
            AssertEquals(1, reader.DocFreq(new Term("e" + j, "aaa")));
            AssertEquals(1, reader.DocFreq(new Term("f" + j, "aaa")));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDiverseDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetRAMBufferSizeMB(0.5));
        int n = AtLeast(1);
        for (int i = 0; i < n; i++)
        {
            // First, docs where every term is unique (heavy on
            // Posting instances)
            for (int j = 0; j < 100; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                for (int k = 0; k < 100; k++)
                {
                    doc.Add(NewField("field", Convert.ToString(Random().NextInt()), storedTextType));
                }

                writer.AddDocument(doc);
            }

            // Next, many single term docs where only one term
            // occurs (heavy on byte blocks)
            for (int j = 0; j < 100; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("field", "aaa aaa aaa aaa aaa aaa aaa aaa aaa aaa", storedTextType));
                writer.AddDocument(doc);
            }

            // Next, many single term docs where only one term
            // occurs but the terms are very long (heavy on
            // char[] arrays)
            for (int j = 0; j < 100; j++)
            {
                StringBuilder b = new StringBuilder();
                string x = Convert.ToString(j) + ".";
                for (int k = 0; k < 1000; k++)
                    b.Append(x);
                string longTerm = b.ToString();
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewField("field", longTerm, storedTextType));
                writer.AddDocument(doc);
            }
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long totalHits = searcher.Count(new TermQuery(new Term("field", "aaa")));
        AssertEquals(n * 100, totalHits);
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-4398
    public virtual void TestRotatingFieldNames()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("TestIndexWriter.testChangingFields"));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetRAMBufferSizeMB(0.2);
        iwc.SetMaxBufferedDocs(-1);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int upto = 0;
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        int firstDocCount = -1;
        for (int iter = 0; iter < 10; iter++)
        {
            int startFlushCount = w.GetFlushCount();
            int docCount = 0;
            while (w.GetFlushCount() == startFlushCount)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                for (int i = 0; i < 10; i++)
                {
                    doc.Add(new Org.Apache.Lucene.Document.Field("field" + (upto++), "content", ft));
                }

                w.AddDocument(doc);
                docCount++;
            }

            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter + " flushed after docCount=" + docCount);
            }

            if (iter == 0)
            {
                firstDocCount = docCount;
            }

            AssertTrue("flushed after too few docs: first segment flushed at docCount=" + firstDocCount + ", but current segment flushed after docCount=" + docCount + "; iter=" + iter, ((float)(docCount)) / firstDocCount > 0.9);
            if (upto > 5000)
            {
                // Start re-using field names after a while
                // ... important because otherwise we can OOME due
                // to too many FieldInfo instances.
                upto = 0;
            }
        }

        w.Dispose();
        dir.Dispose();
    }
}
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
public class TestPKIndexSplitter : LuceneTestCase
{
    public virtual void TestSplit()
    {
        NumberFormat format = new DecimalFormat("000000000", DecimalFormatSymbols.GetInstance(Locale.ROOT));
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetOpenMode(OpenMode.CREATE).SetMergePolicy(NoMergePolicy.INSTANCE));
        for (int x = 0; x < 11; x++)
        {
            Lucene.Document.Document doc = CreateDocument(x, "1", 3, format);
            w.AddDocument(doc);
            if (x % 3 == 0)
                w.Commit();
        }

        for (int x = 11; x < 20; x++)
        {
            Lucene.Document.Document doc = CreateDocument(x, "2", 3, format);
            w.AddDocument(doc);
            if (x % 3 == 0)
                w.Commit();
        }

        w.Dispose();
        Term midTerm = new Term("id", format.Format(11));
        CheckSplitting(dir, midTerm, 11, 9);
        // delete some documents
        w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NoMergePolicy.INSTANCE));
        w.DeleteDocuments(midTerm);
        w.DeleteDocuments(new Term("id", format.Format(2)));
        w.Dispose();
        CheckSplitting(dir, midTerm, 10, 8);
        dir.Dispose();
    }

    private void CheckSplitting(Lucene.Store.Directory dir, Term splitTerm, int leftCount, int rightCount)
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Store.Directory dir2 = NewDirectory();
        PKIndexSplitter splitter = new PKIndexSplitter(dir, dir1, dir2, splitTerm, NewIndexWriterConfig(new MockAnalyzer(Random())), NewIndexWriterConfig(new MockAnalyzer(Random())));
        splitter.Split();
        IndexReader ir1 = DirectoryReader.Open(dir1);
        IndexReader ir2 = DirectoryReader.Open(dir2);
        AssertEquals(leftCount, ir1.NumDocs());
        AssertEquals(rightCount, ir2.NumDocs());
        CheckContents(ir1, "1");
        CheckContents(ir2, "2");
        ir1.Dispose();
        ir2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    private void CheckContents(IndexReader ir, string indexname)
    {
        Bits liveDocs = MultiBits.GetLiveDocs(ir);
        for (int i = 0; i < ir.MaxDoc(); i++)
        {
            if (liveDocs == null || liveDocs[i])
            {
                AssertEquals(indexname, ir.StoredFields().Document(i)["indexname"]);
            }
        }
    }

    private Lucene.Document.Document CreateDocument(int n, string indexName, int numFields, NumberFormat format)
    {
        StringBuilder sb = new StringBuilder();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string id = format.Format(n);
        doc.Add(NewStringField("id", id, Field.Store.YES));
        doc.Add(NewStringField("indexname", indexName, Field.Store.YES));
        sb.Append("a");
        sb.Append(n);
        doc.Add(NewTextField("field1", sb.ToString(), Field.Store.YES));
        sb.Append(" b");
        sb.Append(n);
        for (int i = 1; i < numFields; i++)
        {
            doc.Add(NewTextField("field" + (i + 1), sb.ToString(), Field.Store.YES));
        }

        return doc;
    }
}
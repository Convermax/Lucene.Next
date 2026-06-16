using Lucene.Document;
using Lucene.Index;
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
public class TestMultiPassIndexSplitter : LuceneTestCase
{
    internal IndexReader input;
    internal int NUM_DOCS = 11;
    internal Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Lucene.Document.Document doc;
        for (int i = 0; i < NUM_DOCS; i++)
        {
            doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", i + "", Field.Store.YES));
            doc.Add(NewTextField("f", i + " " + i, Field.Store.YES));
            w.AddDocument(doc);
            if (i % 3 == 0)
                w.Commit();
        }

        w.Commit();
        w.DeleteDocuments(new Term("id", "" + (NUM_DOCS - 1)));
        w.Dispose();
        input = DirectoryReader.Open(dir);
    }

    public override void TearDown()
    {
        input.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// Test round-robin splitting.
    /// </summary>
    public virtual void TestSplitRR()
    {
        MultiPassIndexSplitter splitter = new MultiPassIndexSplitter();
        Lucene.Store.Directory[] dirs = new Lucene.Store.Directory[]
        {
            NewDirectory(),
            NewDirectory(),
            NewDirectory()
        };
        splitter.Split(input, dirs, false);
        IndexReader ir;
        ir = DirectoryReader.Open(dirs[0]);
        // rounding error
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        Lucene.Document.Document doc = ir.StoredFields().Document(0);
        AssertEquals("0", doc["id"]);
        Lucene.Index.TermsEnum te = MultiTerms.GetTerms(ir, "id").GetEnumerator();
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef("1")));
        AssertNotEquals("1", te.Term().Utf8ToString());
        ir.Dispose();
        ir = DirectoryReader.Open(dirs[1]);
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        doc = ir.StoredFields().Document(0);
        AssertEquals("1", doc["id"]);
        te = MultiTerms.GetTerms(ir, "id").GetEnumerator();
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef("0")));
        AssertNotEquals("0", te.Term().Utf8ToString());
        ir.Dispose();
        ir = DirectoryReader.Open(dirs[2]);
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        doc = ir.StoredFields().Document(0);
        AssertEquals("2", doc["id"]);
        te = MultiTerms.GetTerms(ir, "id").GetEnumerator();
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef("1")));
        AssertNotEquals("1", te.Term().Utf8ToString());
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef("0")));
        AssertNotEquals("0", te.Term().Utf8ToString());
        ir.Dispose();
        foreach (Lucene.Store.Directory d in dirs)
            d.Dispose();
    }

    /// <summary>
    /// Test sequential splitting.
    /// </summary>
    public virtual void TestSplitSeq()
    {
        MultiPassIndexSplitter splitter = new MultiPassIndexSplitter();
        Lucene.Store.Directory[] dirs = new Lucene.Store.Directory[]
        {
            NewDirectory(),
            NewDirectory(),
            NewDirectory()
        };
        splitter.Split(input, dirs, true);
        IndexReader ir;
        ir = DirectoryReader.Open(dirs[0]);
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        Lucene.Document.Document doc = ir.StoredFields().Document(0);
        AssertEquals("0", doc["id"]);
        int start = ir.NumDocs();
        ir.Dispose();
        ir = DirectoryReader.Open(dirs[1]);
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        doc = ir.StoredFields().Document(0);
        AssertEquals(start + "", doc["id"]);
        start += ir.NumDocs();
        ir.Dispose();
        ir = DirectoryReader.Open(dirs[2]);
        AssertTrue(ir.NumDocs() - NUM_DOCS / 3 <= 1);
        doc = ir.StoredFields().Document(0);
        AssertEquals(start + "", doc["id"]);
        // make sure the deleted doc is not here
        Lucene.Index.TermsEnum te = MultiTerms.GetTerms(ir, "id").GetEnumerator();
        Term t = new Term("id", (NUM_DOCS - 1) + "");
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef(t.Text())));
        AssertNotEquals(t.Text(), te.Term().Utf8ToString());
        ir.Dispose();
        foreach (Lucene.Store.Directory d in dirs)
            d.Dispose();
    }
}
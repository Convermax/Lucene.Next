using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Search;
public class TestMultiPhraseEnum : LuceneTestCase
{
    /// <summary>
    /// Tests union on one document
    /// </summary>
    public virtual void TestOneDocument()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", "foo bar", Field.Store.NO));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        PostingsEnum p1 = GetOnlyLeafReader(ir).Postings(new Term("field", "foo"), PostingsEnum.POSITIONS);
        PostingsEnum p2 = GetOnlyLeafReader(ir).Postings(new Term("field", "bar"), PostingsEnum.POSITIONS);
        PostingsEnum union = new MultiPhraseQuery.UnionPostingsEnum(Arrays.AsList(p1, p2));
        AssertEquals(-1, union.DocID());
        AssertEquals(0, union.NextDoc());
        AssertEquals(2, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(1, union.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, union.NextDoc());
        ir.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests union on a few documents
    /// </summary>
    public virtual void TestSomeDocuments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", "foo", Field.Store.NO));
        writer.AddDocument(doc);
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", "foo bar", Field.Store.NO));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", "bar", Field.Store.NO));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(writer);
        writer.Dispose();
        PostingsEnum p1 = GetOnlyLeafReader(ir).Postings(new Term("field", "foo"), PostingsEnum.POSITIONS);
        PostingsEnum p2 = GetOnlyLeafReader(ir).Postings(new Term("field", "bar"), PostingsEnum.POSITIONS);
        PostingsEnum union = new MultiPhraseQuery.UnionPostingsEnum(Arrays.AsList(p1, p2));
        AssertEquals(-1, union.DocID());
        AssertEquals(0, union.NextDoc());
        AssertEquals(1, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(2, union.NextDoc());
        AssertEquals(2, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(1, union.NextPosition());
        AssertEquals(3, union.NextDoc());
        AssertEquals(1, union.Freq());
        AssertEquals(0, union.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, union.NextDoc());
        ir.Dispose();
        dir.Dispose();
    }
}
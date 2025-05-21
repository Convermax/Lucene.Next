using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestMaxPosition : LuceneTestCase
{
    public virtual void TestTooBigPosition()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // This is at position 1:
        Token t1 = new Token("foo", 0, 3);
        t1.SetPositionIncrement(2);
        if (Random().NextBoolean())
        {
            t1.SetPayload(new BytesRef(new byte[] { 0x1 }));
        }

        Token t2 = new Token("foo", 4, 7);
        // This should overflow max:
        t2.SetPositionIncrement(IndexWriter.MAX_POSITION);
        if (Random().NextBoolean())
        {
            t2.SetPayload(new BytesRef(new byte[] { 0x1 }));
        }

        doc.Add(new TextField("foo", new CannedTokenStream(new Token[] { t1, t2 })));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iw.AddDocument(doc);
        }));
        // Document should not be visible:
        IndexReader r = DirectoryReader.Open(iw);
        AssertEquals(0, r.NumDocs());
        r.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxPosition()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // This is at position 0:
        Token t1 = new Token("foo", 0, 3);
        if (Random().NextBoolean())
        {
            t1.SetPayload(new BytesRef(new byte[] { 0x1 }));
        }

        Token t2 = new Token("foo", 4, 7);
        t2.SetPositionIncrement(IndexWriter.MAX_POSITION);
        if (Random().NextBoolean())
        {
            t2.SetPayload(new BytesRef(new byte[] { 0x1 }));
        }

        doc.Add(new TextField("foo", new CannedTokenStream(new Token[] { t1, t2 })));
        iw.AddDocument(doc);
        // Document should be visible:
        IndexReader r = DirectoryReader.Open(iw);
        AssertEquals(1, r.NumDocs());
        PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "foo", new BytesRef("foo"));
        // "foo" appears in docID=0
        AssertEquals(0, postings.NextDoc());
        // "foo" appears 2 times in the doc
        AssertEquals(2, postings.Freq());
        // first at pos=0
        AssertEquals(0, postings.NextPosition());
        // next at pos=MAX
        AssertEquals(IndexWriter.MAX_POSITION, postings.NextPosition());
        r.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}
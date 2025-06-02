using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Index;
public class TestBinaryTerms : LuceneTestCase
{
    public virtual void TestBinary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        BytesRef bytes = new BytesRef(2);
        for (int i = 0; i < 256; i++)
        {
            bytes.bytes[0] = (byte)(i);
            bytes.bytes[1] = (byte)((255 - i));
            bytes.length = 2;
            Lucene.Document.Document doc = new Lucene.Document.Document();
            FieldType customType = new FieldType();
            customType.SetStored(true);
            doc.Add(NewField("id", "" + i, customType));
            doc.Add(NewStringField("bytes", bytes, Field.Store.NO));
            iw.AddDocument(doc);
        }

        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        for (int i = 0; i < 256; i++)
        {
            bytes.bytes[0] = (byte)(i);
            bytes.bytes[1] = (byte)((255 - i));
            bytes.length = 2;
            TopDocs docs = @is.Search(new TermQuery(new Term("bytes", bytes)), 5);
            AssertEquals(1, docs.totalHits.Value());
            AssertEquals("" + i, @is.StoredFields().Document(docs.scoreDocs[0].doc)["id"]);
        }

        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        Term term = new Term("foo", new BytesRef(new byte[] { (byte)(0xff), (byte)(0xfe) }));
        AssertEquals("foo:[ff fe]", term.ToString());
    }
}
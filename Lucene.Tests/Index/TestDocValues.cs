using Lucene.Document;
using Lucene.Store;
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
public class TestDocValues : LuceneTestCase
{
    /// <summary>
    /// If the field doesn't exist, we return empty instances: it can easily happen that a segment just
    /// doesn't have any docs with the field.
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetBinary(r, "bogus"));
        AssertNotNull(DocValues.GetNumeric(r, "bogus"));
        AssertNotNull(DocValues.GetSorted(r, "bogus"));
        AssertNotNull(DocValues.GetSortedSet(r, "bogus"));
        AssertNotNull(DocValues.GetSortedNumeric(r, "bogus"));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field just doesnt have any docvalues at all: exception
    /// </summary>
    public virtual void TestMisconfiguredField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedNumeric(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field with numeric docvalues
    /// </summary>
    public virtual void TestNumericField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 3));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetNumeric(r, "foo"));
        AssertNotNull(DocValues.GetSortedNumeric(r, "foo"));
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field with binary docvalues
    /// </summary>
    public virtual void TestBinaryField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetBinary(r, "foo"));
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedNumeric(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field with sorted docvalues
    /// </summary>
    public virtual void TestSortedField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSorted(r, "foo"));
        AssertNotNull(DocValues.GetSortedSet(r, "foo"));
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedNumeric(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field with sortedset docvalues
    /// </summary>
    public virtual void TestSortedSetField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSortedSet(r, "foo"));
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedNumeric(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// field with sortednumeric docvalues
    /// </summary>
    public virtual void TestSortedNumericField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("foo", 3));
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSortedNumeric(r, "foo"));
        // errors
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddNullNumericDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        if (Random().NextBoolean())
        {
            doc.Add(new NumericDocValuesField("foo", null));
        }
        else
        {
            doc.Add(new BinaryDocValuesField("foo", null));
        }

        ArgumentException iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => iw.AddDocument(doc)));
        AssertEquals("field=\"foo\": null value not allowed", iae.GetMessage());
        IOUtils.Dispose(iw, dir);
    }
}
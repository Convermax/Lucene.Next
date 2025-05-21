using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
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
public class TestDocValues : LuceneTestCase
{
    /// <summary>
    /// If the field doesn't exist, we return empty instances: it can easily happen that a segment just
    /// doesn't have any docs with the field.
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("foo", 3));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetNumeric(r, "foo"));
        AssertNotNull(DocValues.GetSortedNumeric(r, "foo"));
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetBinary(r, "foo"));
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSorted(r, "foo"));
        AssertNotNull(DocValues.GetSortedSet(r, "foo"));
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("foo", new BytesRef("bar")));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSortedSet(r, "foo"));
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("foo", 3));
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw);
        LeafReader r = GetOnlyLeafReader(dr);
        // ok
        AssertNotNull(DocValues.GetSortedNumeric(r, "foo"));
        // errors
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetBinary(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetNumeric(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSorted(r, "foo");
        }));
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            DocValues.GetSortedSet(r, "foo");
        }));
        dr.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddNullNumericDocValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        if (Random().NextBoolean())
        {
            doc.Add(new NumericDocValuesField("foo", null));
        }
        else
        {
            doc.Add(new BinaryDocValuesField("foo", null));
        }

        ArgumentException iae = ExpectThrows(typeof(ArgumentException), (() => iw.AddDocument(doc)));
        AssertEquals("field=\"foo\": null value not allowed", iae.GetMessage());
        IOUtils.Dispose(iw, dir);
    }
}
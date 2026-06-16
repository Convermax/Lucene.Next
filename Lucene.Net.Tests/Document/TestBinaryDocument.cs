using Lucene.Index;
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

namespace Lucene.Document;
public class TestBinaryDocument : LuceneTestCase
{
    internal string binaryValStored = "this text will be stored as a byte array in the index";
    internal string binaryValCompressed = "this text will be also stored and compressed as a byte array in the index";
    public virtual void TestBinaryFieldInIndex()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        StoredField binaryFldStored = new StoredField("binaryStored", binaryValStored.GetBytes(StandardCharsets.UTF_8));
        Lucene.Document.Field stringFldStored = new Lucene.Document.Field("stringStored", binaryValStored, ft);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(binaryFldStored);
        doc.Add(stringFldStored);
        /* test for field count */
        AssertEquals(2, doc.GetFields().Count);
        /* add the doc to a ram index */
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(doc);
        /* open a reader and fetch the document */
        IndexReader reader = writer.GetReader();
        Lucene.Document.Document docFromReader = reader.StoredFields().Document(0);
        AssertTrue(docFromReader != null);
        /* fetch the binary stored field and compare its content with the original one */
        BytesRef bytes = docFromReader.GetBinaryValue("binaryStored");
        AssertNotNull(bytes);
        string binaryFldStoredTest = new string (bytes.bytes, bytes.offset, bytes.length, StandardCharsets.UTF_8);
        AssertTrue(binaryFldStoredTest.Equals(binaryValStored));
        /* fetch the string field and compare its content with the original one */
        string stringFldStoredTest = docFromReader["stringStored"];
        AssertTrue(stringFldStoredTest.Equals(binaryValStored));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryFieldFromDataInputInIndex()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        byte[] byteArray = binaryValStored.GetBytes(StandardCharsets.UTF_8);
        StoredFieldDataInput storedFieldDataInput = new StoredFieldDataInput(new ByteArrayDataInput(byteArray));
        StoredField binaryFldStored = new StoredField("binaryStored", storedFieldDataInput);
        Lucene.Document.Field stringFldStored = new Lucene.Document.Field("stringStored", binaryValStored, ft);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(binaryFldStored);
        doc.Add(stringFldStored);
        /* test for field count */
        AssertEquals(2, doc.GetFields().Count);
        /* add the doc to a ram index */
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(doc);
        /* open a reader and fetch the document */
        IndexReader reader = writer.GetReader();
        Lucene.Document.Document docFromReader = reader.StoredFields().Document(0);
        AssertTrue(docFromReader != null);
        /* fetch the binary stored field and compare its content with the original one */
        BytesRef bytes = docFromReader.GetBinaryValue("binaryStored");
        AssertNotNull(bytes);
        string binaryFldStoredTest = new string (bytes.bytes, bytes.offset, bytes.length, StandardCharsets.UTF_8);
        AssertTrue(binaryFldStoredTest.Equals(binaryValStored));
        /* fetch the string field and compare its content with the original one */
        string stringFldStoredTest = docFromReader["stringStored"];
        AssertTrue(stringFldStoredTest.Equals(binaryValStored));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}
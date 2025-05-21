using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Document;
public class TestBinaryDocument : LuceneTestCase
{
    internal string binaryValStored = "this text will be stored as a byte array in the index";
    internal string binaryValCompressed = "this text will be also stored and compressed as a byte array in the index";
    public virtual void TestBinaryFieldInIndex()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        StoredField binaryFldStored = new StoredField("binaryStored", binaryValStored.GetBytes(StandardCharsets.UTF_8));
        Org.Apache.Lucene.Document.Field stringFldStored = new Org.Apache.Lucene.Document.Field("stringStored", binaryValStored, ft);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(binaryFldStored);
        doc.Add(stringFldStored);
        /// <summary>
        /// test for field count
        /// </summary>
        AssertEquals(2, doc.GetFields().Count);
        /// <summary>
        /// add the doc to a ram index
        /// </summary>
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(doc);
        /// <summary>
        /// open a reader and fetch the document
        /// </summary>
        IndexReader reader = writer.GetReader();
        Org.Apache.Lucene.Document.Document docFromReader = reader.StoredFields().Document(0);
        AssertTrue(docFromReader != null);
        /// <summary>
        /// fetch the binary stored field and compare its content with the original one
        /// </summary>
        BytesRef bytes = docFromReader.GetBinaryValue("binaryStored");
        AssertNotNull(bytes);
        string binaryFldStoredTest = new string (bytes.bytes, bytes.offset, bytes.length, StandardCharsets.UTF_8);
        AssertTrue(binaryFldStoredTest.Equals(binaryValStored));
        /// <summary>
        /// fetch the string field and compare its content with the original one
        /// </summary>
        string stringFldStoredTest = docFromReader["stringStored"];
        AssertTrue(stringFldStoredTest.Equals(binaryValStored));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}
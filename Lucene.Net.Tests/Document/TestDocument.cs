using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestDocument : LuceneTestCase
{
    internal string binaryVal = "this text will be stored as a byte array in the index";
    internal string binaryVal2 = "this text will be also stored as a byte array in the index";
    public virtual void TestBinaryField()
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType();
        ft.SetStored(true);
        Org.Apache.Lucene.Document.Field stringFld = new Org.Apache.Lucene.Document.Field("string", binaryVal, ft);
        StoredField binaryFld = new StoredField("binary", binaryVal.GetBytes(StandardCharsets.UTF_8));
        StoredField binaryFld2 = new StoredField("binary", binaryVal2.GetBytes(StandardCharsets.UTF_8));
        doc.Add(stringFld);
        doc.Add(binaryFld);
        AssertEquals(2, doc.GetFields().Count);
        AssertTrue(binaryFld.BinaryValue() != null);
        AssertTrue(binaryFld.FieldType().Stored());
        AssertEquals(IndexOptions.NONE, binaryFld.FieldType().IndexOptions());
        string binaryTest = doc.GetBinaryValue("binary").Utf8ToString();
        AssertTrue(binaryTest.Equals(binaryVal));
        string stringTest = doc["string"];
        AssertTrue(binaryTest.Equals(stringTest));
        doc.Add(binaryFld2);
        AssertEquals(3, doc.GetFields().Count);
        BytesRef[] binaryTests = doc.GetBinaryValues("binary");
        AssertEquals(2, binaryTests.Length);
        binaryTest = binaryTests[0].Utf8ToString();
        string binaryTest2 = binaryTests[1].Utf8ToString();
        AssertFalse(binaryTest.Equals(binaryTest2));
        AssertTrue(binaryTest.Equals(binaryVal));
        AssertTrue(binaryTest2.Equals(binaryVal2));
        doc.RemoveField("string");
        AssertEquals(2, doc.GetFields().Count);
        doc.RemoveFields("binary");
        AssertEquals(0, doc.GetFields().Count);
    }

    /// <summary>
    /// Tests {@link Document#removeField(String)} method for a brand new Document that has not been
    /// indexed yet.
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestRemoveForNewDocument()
    {
        Org.Apache.Lucene.Document.Document doc = MakeDocumentWithFields();
        AssertEquals(10, doc.GetFields().Count);
        doc.RemoveFields("keyword");
        AssertEquals(8, doc.GetFields().Count);
        // removing non-existing fields is
        doc.RemoveFields("doesnotexists");
        // siltenlty ignored
        // removing a field more than once
        doc.RemoveFields("keyword");
        AssertEquals(8, doc.GetFields().Count);
        doc.RemoveField("text");
        AssertEquals(7, doc.GetFields().Count);
        doc.RemoveField("text");
        AssertEquals(6, doc.GetFields().Count);
        doc.RemoveField("text");
        AssertEquals(6, doc.GetFields().Count);
        // removing non-existing fields is
        doc.RemoveField("doesnotexists");
        // siltenlty ignored
        AssertEquals(6, doc.GetFields().Count);
        doc.RemoveFields("unindexed");
        AssertEquals(4, doc.GetFields().Count);
        doc.RemoveFields("unstored");
        AssertEquals(2, doc.GetFields().Count);
        // removing non-existing fields is
        doc.RemoveFields("doesnotexists");
        // siltenlty ignored
        AssertEquals(2, doc.GetFields().Count);
        doc.RemoveFields("indexed_not_tokenized");
        AssertEquals(0, doc.GetFields().Count);
    }

    public virtual void TestConstructorExceptions()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        // okay
        new Org.Apache.Lucene.Document.Field("name", "value", ft);
        // okay
        new StringField("name", "value", Field.Store.NO);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Org.Apache.Lucene.Document.Field("name", "value", new FieldType());
        }));
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        // okay
        new Org.Apache.Lucene.Document.Field("name", "value", ft);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft2 = new FieldType();
        ft2.SetStored(true);
        ft2.SetStoreTermVectors(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("name", "value", ft2));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestClearDocument()
    {
        Org.Apache.Lucene.Document.Document doc = MakeDocumentWithFields();
        AssertEquals(10, doc.GetFields().Count);
        doc.Clear();
        AssertEquals(0, doc.GetFields().Count);
    }

    /// <summary>
    /// test that Document.getFields() actually returns an immutable list
    /// </summary>
    public virtual void TestGetFieldsImmutable()
    {
        Org.Apache.Lucene.Document.Document doc = MakeDocumentWithFields();
        AssertEquals(10, doc.GetFields().Count);
        IList<IndexableField> fields = doc.GetFields();
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            fields.Add(new StringField("name", "value", Field.Store.NO));
        }));
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            fields.Clear();
        }));
    }

    /// <summary>
    /// Tests {@link Document#getValues(String)} method for a brand new Document that has not been
    /// indexed yet.
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestGetValuesForNewDocument()
    {
        DoAssert(MakeDocumentWithFields(), false);
    }

    /// <summary>
    /// Tests {@link Document#getValues(String)} method for a Document retrieved from an index.
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestGetValuesForIndexedDocument()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(MakeDocumentWithFields());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // search for something that does exist
        Query query = new TermQuery(new Term("keyword", "test1"));
        // ensure that queries return expected results without DateFilter first
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        DoAssert(searcher.StoredFields().Document(hits[0].doc), true);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestGetValues()
    {
        Org.Apache.Lucene.Document.Document doc = MakeDocumentWithFields();
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("keyword"));
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("text"));
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("unindexed"));
        AssertArrayEquals(new string[0], doc.GetValues("nope"));
    }

    public virtual void TestPositionIncrementMultiFields()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(MakeDocumentWithFields());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        PhraseQuery query = new PhraseQuery("indexed_not_tokenized", "test1", "test2");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        DoAssert(searcher.StoredFields().Document(hits[0].doc), true);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private Org.Apache.Lucene.Document.Document MakeDocumentWithFields()
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType stored = new FieldType();
        stored.SetStored(true);
        FieldType indexedNotTokenized = new FieldType();
        indexedNotTokenized.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        indexedNotTokenized.SetTokenized(false);
        doc.Add(new StringField("keyword", "test1", Field.Store.YES));
        doc.Add(new StringField("keyword", "test2", Field.Store.YES));
        doc.Add(new TextField("text", "test1", Field.Store.YES));
        doc.Add(new TextField("text", "test2", Field.Store.YES));
        doc.Add(new Org.Apache.Lucene.Document.Field("unindexed", "test1", stored));
        doc.Add(new Org.Apache.Lucene.Document.Field("unindexed", "test2", stored));
        doc.Add(new TextField("unstored", "test1", Field.Store.NO));
        doc.Add(new TextField("unstored", "test2", Field.Store.NO));
        doc.Add(new Org.Apache.Lucene.Document.Field("indexed_not_tokenized", "test1", indexedNotTokenized));
        doc.Add(new Org.Apache.Lucene.Document.Field("indexed_not_tokenized", "test2", indexedNotTokenized));
        return doc;
    }

    private void DoAssert(Org.Apache.Lucene.Document.Document doc, bool fromIndex)
    {
        IndexableField[] keywordFieldValues = doc.GetFields("keyword");
        IndexableField[] textFieldValues = doc.GetFields("text");
        IndexableField[] unindexedFieldValues = doc.GetFields("unindexed");
        IndexableField[] unstoredFieldValues = doc.GetFields("unstored");
        AssertTrue(keywordFieldValues.Length == 2);
        AssertTrue(textFieldValues.Length == 2);
        AssertTrue(unindexedFieldValues.Length == 2);
        // this test cannot work for documents retrieved from the index
        // since unstored fields will obviously not be returned
        if (!fromIndex)
        {
            AssertTrue(unstoredFieldValues.Length == 2);
        }

        AssertTrue(keywordFieldValues[0].StringValue().Equals("test1"));
        AssertTrue(keywordFieldValues[1].StringValue().Equals("test2"));
        AssertTrue(textFieldValues[0].StringValue().Equals("test1"));
        AssertTrue(textFieldValues[1].StringValue().Equals("test2"));
        AssertTrue(unindexedFieldValues[0].StringValue().Equals("test1"));
        AssertTrue(unindexedFieldValues[1].StringValue().Equals("test2"));
        // this test cannot work for documents retrieved from the index
        // since unstored fields will obviously not be returned
        if (!fromIndex)
        {
            AssertTrue(unstoredFieldValues[0].StringValue().Equals("test1"));
            AssertTrue(unstoredFieldValues[1].StringValue().Equals("test2"));
        }
    }

    public virtual void TestFieldSetValue()
    {
        Org.Apache.Lucene.Document.Field field = new StringField("id", "id1", Field.Store.YES);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(field);
        doc.Add(new StringField("keyword", "test", Field.Store.YES));
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(doc);
        field.SetStringValue("id2");
        writer.AddDocument(doc);
        field.SetStringValue("id3");
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new TermQuery(new Term("keyword", "test"));
        // ensure that queries return expected results without DateFilter first
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        int result = 0;
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc2 = storedFields.Document(hits[i].doc);
            Org.Apache.Lucene.Document.Field f = (Org.Apache.Lucene.Document.Field)(doc2.GetField("id"));
            if (f.StringValue().Equals("id1"))
                result |= 1;
            else if (f.StringValue().Equals("id2"))
                result |= 2;
            else if (f.StringValue().Equals("id3"))
                result |= 4;
            else
                Fail("unexpected id field");
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
        AssertEquals("did not see all IDs", 7, result);
    }

    // LUCENE-3616
    public virtual void TestInvalidFields()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            Tokenizer tok = new MockTokenizer();
            tok.SetReader(new System.IO.StringReader(""));
            new Org.Apache.Lucene.Document.Field("foo", tok, StringField.TYPE_STORED);
        }));
    }

    public virtual void TestNumericFieldAsString()
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StoredField("int", 5));
        AssertEquals("5", doc["int"]);
        AssertNull(doc["somethingElse"]);
        doc.Add(new StoredField("int", 4));
        AssertArrayEquals(new string[] { "5", "4" }, doc.GetValues("int"));
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        Org.Apache.Lucene.Document.Document sdoc = ir.StoredFields().Document(0);
        AssertEquals("5", sdoc["int"]);
        AssertNull(sdoc["somethingElse"]);
        AssertArrayEquals(new string[] { "5", "4" }, sdoc.GetValues("int"));
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}
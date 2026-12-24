using System.Text;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Documents;

public class TestDocument : LuceneTestCase
{
    internal string binaryVal = "this text will be stored as a byte array in the index";
    internal string binaryVal2 = "this text will be also stored as a byte array in the index";
    public virtual void TestBinaryField()
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        FieldType ft = new FieldType();
        ft.SetStored(true);
        Lucene.Documents.Field stringFld = new Lucene.Documents.Field("string", binaryVal, ft);
        StoredField binaryFld = new StoredField("binary", binaryVal.GetBytes(Encoding.UTF8));
        StoredField binaryFld2 = new StoredField("binary", binaryVal2.GetBytes(Encoding.UTF8));
        doc.Add(stringFld);
        doc.Add(binaryFld);
        AssertThat(doc.GetFields(), HasSize(2));
        AssertThat(binaryFld.BinaryValue(), NotNullValue());
        AssertTrue(binaryFld.FieldType().IsStored);
        AssertEquals(IndexOptions.NONE, binaryFld.FieldType().IndexOptions);
        string binaryTest = doc.GetBinaryValue("binary").Utf8ToString();
        AssertThat(binaryTest, EqualTo(binaryVal));
        string stringTest = doc["string"];
        AssertThat(binaryTest, EqualTo(stringTest));
        doc.Add(binaryFld2);
        AssertThat(doc.GetFields(), HasSize(3));
        BytesRef[] binaryTests = doc.GetBinaryValues("binary");
        AssertThat(binaryTests, ArrayWithSize(2));
        binaryTest = binaryTests[0].Utf8ToString();
        string binaryTest2 = binaryTests[1].Utf8ToString();
        AssertThat(binaryTest, Not(EqualTo(binaryTest2)));
        AssertThat(binaryTest, EqualTo(binaryVal));
        AssertThat(binaryTest2, EqualTo(binaryVal2));
        doc.RemoveField("string");
        AssertThat(doc.GetFields(), HasSize(2));
        doc.RemoveFields("binary");
        AssertThat(doc.GetFields(), Empty());
    }

    /// <summary>
    /// Tests {@link Document#removeField(String)} method for a brand new Document that has not been
    /// indexed yet.
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestRemoveForNewDocument()
    {
        Lucene.Documents.Document doc = MakeDocumentWithFields();
        AssertThat(doc.GetFields(), HasSize(10));
        doc.RemoveFields("keyword");
        AssertThat(doc.GetFields(), HasSize(8));
        // removing non-existing fields is
        doc.RemoveFields("doesnotexists");
        // silently ignored
        // removing a field more than once
        doc.RemoveFields("keyword");
        AssertThat(doc.GetFields(), HasSize(8));
        doc.RemoveField("text");
        AssertThat(doc.GetFields(), HasSize(7));
        doc.RemoveField("text");
        AssertThat(doc.GetFields(), HasSize(6));
        doc.RemoveField("text");
        AssertThat(doc.GetFields(), HasSize(6));
        // removing non-existing fields is
        doc.RemoveField("doesnotexists");
        // silently ignored
        AssertThat(doc.GetFields(), HasSize(6));
        doc.RemoveFields("unindexed");
        AssertThat(doc.GetFields(), HasSize(4));
        doc.RemoveFields("unstored");
        AssertThat(doc.GetFields(), HasSize(2));
        // removing non-existing fields is
        doc.RemoveFields("doesnotexists");
        // silently ignored
        AssertThat(doc.GetFields(), HasSize(2));
        doc.RemoveFields("indexed_not_tokenized");
        AssertThat(doc.GetFields(), Empty());
    }

    public virtual void TestConstructorExceptions()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        // okay
        new Lucene.Documents.Field("name", "value", ft);
        // okay
        new StringField("name", "value", Field.Store.NO);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Lucene.Documents.Field("name", "value", new FieldType());
        }));
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        // okay
        new Lucene.Documents.Field("name", "value", ft);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        FieldType ft2 = new FieldType();
        ft2.SetStored(true);
        ft2.SetStoreTermVectors(true);
        doc.Add(new Lucene.Documents.Field("name", "value", ft2));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestClearDocument()
    {
        Lucene.Documents.Document doc = MakeDocumentWithFields();
        AssertThat(doc.GetFields(), HasSize(10));
        doc.Clear();
        AssertThat(doc.GetFields(), Empty());
    }

    /// <summary>
    /// test that Document.getFields() actually returns an immutable list
    /// </summary>
    public virtual void TestGetFieldsImmutable()
    {
        Lucene.Documents.Document doc = MakeDocumentWithFields();
        AssertThat(doc.GetFields(), HasSize(10));
        IList<IndexableField> fields = doc.GetFields();
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            fields.Add(new StringField("name", "value", Field.Store.NO));
        }));
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(MakeDocumentWithFields());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // search for something that does exist
        Query query = new TermQuery(new Term("keyword", "test1"));
        // ensure that queries return expected results without DateFilter first
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertThat(hits, ArrayWithSize(1));
        DoAssert(searcher.StoredFields().Document(hits[0].doc), true);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestGetValues()
    {
        Lucene.Documents.Document doc = MakeDocumentWithFields();
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("keyword"));
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("text"));
        AssertArrayEquals(new string[] { "test1", "test2" }, doc.GetValues("unindexed"));
        AssertArrayEquals(new string[0], doc.GetValues("nope"));
    }

    public virtual void TestPositionIncrementMultiFields()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(MakeDocumentWithFields());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        PhraseQuery query = new PhraseQuery("indexed_not_tokenized", "test1", "test2");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertThat(hits, ArrayWithSize(1));
        DoAssert(searcher.StoredFields().Document(hits[0].doc), true);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private Lucene.Documents.Document MakeDocumentWithFields()
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        FieldType stored = new FieldType();
        stored.SetStored(true);
        FieldType indexedNotTokenized = new FieldType();
        indexedNotTokenized.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        indexedNotTokenized.SetTokenized(false);
        doc.Add(new StringField("keyword", "test1", Field.Store.YES));
        doc.Add(new StringField("keyword", "test2", Field.Store.YES));
        doc.Add(new TextField("text", "test1", Field.Store.YES));
        doc.Add(new TextField("text", "test2", Field.Store.YES));
        doc.Add(new Lucene.Documents.Field("unindexed", "test1", stored));
        doc.Add(new Lucene.Documents.Field("unindexed", "test2", stored));
        doc.Add(new TextField("unstored", "test1", Field.Store.NO));
        doc.Add(new TextField("unstored", "test2", Field.Store.NO));
        doc.Add(new Lucene.Documents.Field("indexed_not_tokenized", "test1", indexedNotTokenized));
        doc.Add(new Lucene.Documents.Field("indexed_not_tokenized", "test2", indexedNotTokenized));
        return doc;
    }

    private void DoAssert(Lucene.Documents.Document doc, bool fromIndex)
    {
        IndexableField[] keywordFieldValues = doc.GetFields("keyword");
        IndexableField[] textFieldValues = doc.GetFields("text");
        IndexableField[] unindexedFieldValues = doc.GetFields("unindexed");
        IndexableField[] unstoredFieldValues = doc.GetFields("unstored");
        AssertThat(keywordFieldValues, ArrayWithSize(2));
        AssertThat(textFieldValues, ArrayWithSize(2));
        AssertThat(unindexedFieldValues, ArrayWithSize(2));
        // this test cannot work for documents retrieved from the index
        // since unstored fields will obviously not be returned
        if (!fromIndex)
        {
            AssertThat(unstoredFieldValues, ArrayWithSize(2));
        }

        AssertThat(keywordFieldValues[0].StringValue(), EqualTo("test1"));
        AssertThat(keywordFieldValues[1].StringValue(), EqualTo("test2"));
        AssertThat(textFieldValues[0].StringValue(), EqualTo("test1"));
        AssertThat(textFieldValues[1].StringValue(), EqualTo("test2"));
        AssertThat(unindexedFieldValues[0].StringValue(), EqualTo("test1"));
        AssertThat(unindexedFieldValues[1].StringValue(), EqualTo("test2"));
        // this test cannot work for documents retrieved from the index
        // since unstored fields will obviously not be returned
        if (!fromIndex)
        {
            AssertThat(unstoredFieldValues[0].StringValue(), EqualTo("test1"));
            AssertThat(unstoredFieldValues[1].StringValue(), EqualTo("test2"));
        }
    }

    public virtual void TestFieldSetValue()
    {
        Lucene.Documents.Field field = new StringField("id", "id1", Field.Store.YES);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(field);
        doc.Add(new StringField("keyword", "test", Field.Store.YES));
        Lucene.Store.Directory dir = NewDirectory();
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
        AssertThat(hits, ArrayWithSize(3));
        HashSet<string> seen = new HashSet<string>();
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Documents.Document doc2 = storedFields.Document(hits[i].doc);
            Lucene.Documents.Field f = (Lucene.Documents.Field)(doc2.GetField("id"));
            switch (f.StringValue())
            {
                case "id1":
                case "id2":
                case "id3":
                    seen.Add(f.StringValue());
                    break;
                default:
                    Fail("unexpected id field");
                    break;
            }
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
        AssertThat("did not see all IDs", seen, ContainsInAnyOrder("id1", "id2", "id3"));
    }

    // LUCENE-3616
    public virtual void TestInvalidFields()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Tokenizer tok = new MockTokenizer();
            tok.SetReader(new System.IO.StringReader(""));
            new Lucene.Documents.Field("foo", tok, StringField.TYPE_STORED);
        }));
    }

    public virtual void TestNumericFieldAsString()
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StoredField("int", 5));
        AssertThat(doc["int"], EqualTo("5"));
        AssertThat(doc["somethingElse"], NullValue());
        doc.Add(new StoredField("int", 4));
        AssertThat(doc.GetValues("int"), ArrayContaining("5", "4"));
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(doc);
        Lucene.Index.DirectoryReader ir = iw.GetReader();
        Lucene.Documents.Document sdoc = ir.StoredFields().Document(0);
        AssertThat(sdoc["int"], EqualTo("5"));
        AssertThat(sdoc["somethingElse"], NullValue());
        AssertThat(doc.GetValues("int"), ArrayContaining("5", "4"));
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}

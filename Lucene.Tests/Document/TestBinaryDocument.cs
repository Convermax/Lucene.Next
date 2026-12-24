using System.Text;
using J2N.Text;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Document;

public class TestBinaryDocument : LuceneTestCase
{
    internal string binaryValStored = "this text will be stored as a byte array in the index";
    internal string binaryValCompressed = "this text will be also stored and compressed as a byte array in the index";
    public virtual void TestBinaryFieldInIndex()
    {
        FieldType ft = new FieldType();
        ft.SetStored(true);
        StoredField binaryFldStored = new StoredField("binaryStored", binaryValStored.GetBytes(Encoding.UTF8));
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
        string binaryFldStoredTest = Encoding.UTF8.GetString(bytes.bytes, bytes.offset, bytes.length);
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
        byte[] byteArray = binaryValStored.GetBytes(Encoding.UTF8);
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
        string binaryFldStoredTest = Encoding.UTF8.GetString(bytes.bytes, bytes.offset, bytes.length);
        AssertTrue(binaryFldStoredTest.Equals(binaryValStored));
        /* fetch the string field and compare its content with the original one */
        string stringFldStoredTest = docFromReader["stringStored"];
        AssertTrue(stringFldStoredTest.Equals(binaryValStored));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}

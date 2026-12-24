using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Documents;

public class TestKeywordField : LuceneTestCase
{
    public virtual void TestSetBytesValue()
    {
        Lucene.Documents.Field[] fields = new Lucene.Documents.Field[]
        {
            new KeywordField("name", NewBytesRef("value"), Field.Store.NO),
            new KeywordField("name", NewBytesRef("value"), Field.Store.YES)
        };
        foreach (Lucene.Documents.Field field in fields)
        {
            AssertEquals(NewBytesRef("value"), field.BinaryValue());
            AssertNull(field.StringValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals(NewBytesRef("value"), field.StoredValue().GetBinaryValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }

            field.SetBytesValue(NewBytesRef("value2"));
            AssertEquals(NewBytesRef("value2"), field.BinaryValue());
            AssertNull(field.StringValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals(NewBytesRef("value2"), field.StoredValue().GetBinaryValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestSetStringValue()
    {
        Lucene.Documents.Field[] fields = new Lucene.Documents.Field[]
        {
            new KeywordField("name", "value", Field.Store.NO),
            new KeywordField("name", "value", Field.Store.YES)
        };
        foreach (Lucene.Documents.Field field in fields)
        {
            AssertEquals("value", field.StringValue());
            AssertEquals(NewBytesRef("value"), field.BinaryValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals("value", field.StoredValue().GetStringValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }

            field.SetStringValue("value2");
            AssertEquals("value2", field.StringValue());
            AssertEquals(NewBytesRef("value2"), field.BinaryValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals("value2", field.StoredValue().GetStringValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestIndexBytesValue()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(Collections.Singleton(new KeywordField("field", NewBytesRef("value"), Field.Store.YES)));
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leaf = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum terms = leaf.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("value"), terms.Next());
        AssertNull(terms.Next());
        SortedSetDocValues values = leaf.GetSortedSetDocValues("field");
        AssertTrue(values.AdvanceExact(0));
        AssertEquals(1, values.DocValueCount());
        AssertEquals(0L, values.NextOrd());
        AssertEquals(new BytesRef("value"), values.LookupOrd(0));
        Lucene.Documents.Document storedDoc = leaf.StoredFields().Document(0);
        AssertEquals(new BytesRef("value"), storedDoc.GetBinaryValue("field"));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexStringValue()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(Collections.Singleton(new KeywordField("field", "value", Field.Store.YES)));
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leaf = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum terms = leaf.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("value"), terms.Next());
        AssertNull(terms.Next());
        SortedSetDocValues values = leaf.GetSortedSetDocValues("field");
        AssertTrue(values.AdvanceExact(0));
        AssertEquals(1, values.DocValueCount());
        AssertEquals(0L, values.NextOrd());
        AssertEquals(new BytesRef("value"), values.LookupOrd(0));
        Lucene.Documents.Document storedDoc = leaf.StoredFields().Document(0);
        AssertEquals("value", storedDoc["field"]);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestValueClone()
    {
        IList<BytesRef> values = new List<BytesRef>(100);
        for (int i = 0; i < 100; i++)
        {
            string s = TestUtil.RandomSimpleString(Random(), 10, 20);
            values.Add(new BytesRef(s));
        }

        // Make sure we don't modify the input values array.
        IList<BytesRef> expected = new List<BytesRef>(values);
        KeywordField.NewSetQuery("f", values);
        AssertEquals(expected, values);
    }
}

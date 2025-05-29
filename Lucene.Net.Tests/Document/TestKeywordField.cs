using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Document;
public class TestKeywordField : LuceneTestCase
{
    public virtual void TestSetBytesValue()
    {
        Org.Apache.Lucene.Document.Field[] fields = new Org.Apache.Lucene.Document.Field[]
        {
            new KeywordField("name", NewBytesRef("value"), Field.Store.NO),
            new KeywordField("name", NewBytesRef("value"), Field.Store.YES)
        };
        foreach (Org.Apache.Lucene.Document.Field field in fields)
        {
            AssertEquals(NewBytesRef("value"), field.BinaryValue());
            AssertNull(field.StringValue());
            if (field.FieldType().Stored())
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
            if (field.FieldType().Stored())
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
        Org.Apache.Lucene.Document.Field[] fields = new Org.Apache.Lucene.Document.Field[]
        {
            new KeywordField("name", "value", Field.Store.NO),
            new KeywordField("name", "value", Field.Store.YES)
        };
        foreach (Org.Apache.Lucene.Document.Field field in fields)
        {
            AssertEquals("value", field.StringValue());
            AssertEquals(NewBytesRef("value"), field.BinaryValue());
            if (field.FieldType().Stored())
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
            if (field.FieldType().Stored())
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(Collections.Singleton(new KeywordField("field", NewBytesRef("value"), Field.Store.YES)));
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leaf = GetOnlyLeafReader(reader);
        Org.Apache.Lucene.Index.TermsEnum terms = leaf.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("value"), terms.Next());
        AssertNull(terms.Next());
        SortedSetDocValues values = leaf.GetSortedSetDocValues("field");
        AssertTrue(values.AdvanceExact(0));
        AssertEquals(1, values.DocValueCount());
        AssertEquals(0L, values.NextOrd());
        AssertEquals(new BytesRef("value"), values.LookupOrd(0));
        Org.Apache.Lucene.Document.Document storedDoc = leaf.StoredFields().Document(0);
        AssertEquals(new BytesRef("value"), storedDoc.GetBinaryValue("field"));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexStringValue()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(Collections.Singleton(new KeywordField("field", "value", Field.Store.YES)));
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leaf = GetOnlyLeafReader(reader);
        Org.Apache.Lucene.Index.TermsEnum terms = leaf.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("value"), terms.Next());
        AssertNull(terms.Next());
        SortedSetDocValues values = leaf.GetSortedSetDocValues("field");
        AssertTrue(values.AdvanceExact(0));
        AssertEquals(1, values.DocValueCount());
        AssertEquals(0L, values.NextOrd());
        AssertEquals(new BytesRef("value"), values.LookupOrd(0));
        Org.Apache.Lucene.Document.Document storedDoc = leaf.StoredFields().Document(0);
        AssertEquals("value", storedDoc["field"]);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestValueClone()
    {
        IList<BytesRef> values = new List(100);
        for (int i = 0; i < 100; i++)
        {
            string s = TestUtil.RandomSimpleString(Random(), 10, 20);
            values.Add(new BytesRef(s));
        }

        // Make sure we don't modify the input values array.
        IList<BytesRef> expected = new List(values);
        KeywordField.NewSetQuery("f", values);
        AssertEquals(expected, values);
    }
}
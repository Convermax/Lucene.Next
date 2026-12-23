using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
public class TestField : LuceneTestCase
{
    public virtual void TestDoublePoint()
    {
        Lucene.Document.Field field = new DoublePoint("foo", 5D);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        // ok
        field.SetDoubleValue(6D);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6D, field.NumericValue().DoubleValue(), 0.0D);
        AssertEquals("DoublePoint <foo:6.0>", field.ToString());
    }

    public virtual void TestDoublePoint2D()
    {
        DoublePoint field = new DoublePoint("foo", 5D, 4D);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        // ok
        field.SetDoubleValues(6D, 7D);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            field.NumericValue();
        }));
        AssertTrue(expected.GetMessage().Contains("cannot convert to a single numeric value"));
        AssertEquals("DoublePoint <foo:6.0,7.0>", field.ToString());
    }

    public virtual void TestDoubleDocValuesField()
    {
        DoubleDocValuesField field = new DoubleDocValuesField("foo", 5D);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        // ok
        field.SetDoubleValue(6D);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6D, BitConverter.Int64BitsToDouble(field.NumericValue().LongValue()), 0.0D);
    }

    public virtual void TestFloatDocValuesField()
    {
        FloatDocValuesField field = new FloatDocValuesField("foo", 5F);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        // ok
        field.SetFloatValue(6F);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6F, FloatUtils.IntBitsToFloat(field.NumericValue().IntValue()), 0.0F);
    }

    public virtual void TestFloatPoint()
    {
        Lucene.Document.Field field = new FloatPoint("foo", 5F);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        // ok
        field.SetFloatValue(6F);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6F, field.NumericValue().FloatValue(), 0.0F);
        AssertEquals("FloatPoint <foo:6.0>", field.ToString());
    }

    public virtual void TestFloatPoint2D()
    {
        FloatPoint field = new FloatPoint("foo", 5F, 4F);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        // ok
        field.SetFloatValues(6F, 7F);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            field.NumericValue();
        }));
        AssertTrue(expected.GetMessage().Contains("cannot convert to a single numeric value"));
        AssertEquals("FloatPoint <foo:6.0,7.0>", field.ToString());
    }

    public virtual void TestIntPoint()
    {
        Lucene.Document.Field field = new IntPoint("foo", 5);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        // ok
        field.SetIntValue(6);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6, field.NumericValue().IntValue());
        AssertEquals("IntPoint <foo:6>", field.ToString());
    }

    public virtual void TestIntPoint2D()
    {
        IntPoint field = new IntPoint("foo", 5, 4);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        // ok
        field.SetIntValues(6, 7);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            field.NumericValue();
        }));
        AssertTrue(expected.GetMessage().Contains("cannot convert to a single numeric value"));
        AssertEquals("IntPoint <foo:6,7>", field.ToString());
    }

    public virtual void TestIntField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new IntField("foo", 12, Field.Store.NO),
            new IntField("foo", 12, Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetDoubleValue(field);
            field.SetIntValue(6);
            TrySetLongValue(field);
            TrySetFloatValue(field);
            TrySetLongValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(6, field.NumericValue().IntValue());
            AssertEquals(6, NumericUtils.SortableBytesToInt(field.BinaryValue().bytes, 0));
            AssertEquals("IntField <foo:6>", field.ToString());
            if (field.FieldType().IsStored)
            {
                AssertEquals(6, field.StoredValue().GetIntValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestLongField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new LongField("foo", 12, Field.Store.NO),
            new LongField("foo", 12, Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            field.SetLongValue(6);
            TrySetFloatValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(6L, field.NumericValue().LongValue());
            AssertEquals(6L, NumericUtils.SortableBytesToLong(field.BinaryValue().bytes, 0));
            AssertEquals("LongField <foo:6>", field.ToString());
            if (field.FieldType().IsStored)
            {
                AssertEquals(6, field.StoredValue().GetLongValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestFloatField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new FloatField("foo", 12.6F, Field.Store.NO),
            new FloatField("foo", 12.6F, Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            AssertEquals(12.6F, NumericUtils.SortableIntToFloat(field.NumericValue().IntValue()), 0.0F);
            AssertEquals(12.6F, FloatPoint.DecodeDimension(field.BinaryValue().bytes, 0), 0.0F);
            AssertEquals("FloatField <foo:12.6>", field.ToString());
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            TrySetLongValue(field);
            field.SetFloatValue(-28.8F);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(-28.8F, NumericUtils.SortableIntToFloat(field.NumericValue().IntValue()), 0.0F);
            AssertEquals(-28.8F, FloatPoint.DecodeDimension(field.BinaryValue().bytes, 0), 0.0F);
            AssertEquals("FloatField <foo:-28.8>", field.ToString());
            if (field.FieldType().IsStored)
            {
                AssertEquals(-28.8F, field.StoredValue().GetFloatValue(), 0F);
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestDoubleField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new DoubleField("foo", 12.7, Field.Store.NO),
            new DoubleField("foo", 12.7, Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            AssertEquals(12.7, NumericUtils.SortableLongToDouble(field.NumericValue().LongValue()), 0.0F);
            AssertEquals(12.7, DoublePoint.DecodeDimension(field.BinaryValue().bytes, 0), 0.0F);
            AssertEquals("DoubleField <foo:12.7>", field.ToString());
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetIntValue(field);
            TrySetLongValue(field);
            TrySetFloatValue(field);
            field.SetDoubleValue(-28.8);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(-28.8, NumericUtils.SortableLongToDouble(field.NumericValue().LongValue()), 0.0F);
            AssertEquals(-28.8, DoublePoint.DecodeDimension(field.BinaryValue().bytes, 0), 0.0F);
            AssertEquals("DoubleField <foo:-28.8>", field.ToString());
            if (field.FieldType().IsStored)
            {
                AssertEquals(-28.8, field.StoredValue().GetDoubleValue(), 0D);
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestNumericDocValuesField()
    {
        NumericDocValuesField field = new NumericDocValuesField("foo", 5L);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        // ok
        field.SetLongValue(6);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6L, field.NumericValue().LongValue());
    }

    public virtual void TestLongPoint()
    {
        Lucene.Document.Field field = new LongPoint("foo", 5);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        // ok
        field.SetLongValue(6);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(6, field.NumericValue().IntValue());
        AssertEquals("LongPoint <foo:6>", field.ToString());
    }

    public virtual void TestLongPoint2D()
    {
        LongPoint field = new LongPoint("foo", 5, 4);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        // ok
        field.SetLongValues(6, 7);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            field.NumericValue();
        }));
        AssertTrue(expected.GetMessage().Contains("cannot convert to a single numeric value"));
        AssertEquals("LongPoint <foo:6,7>", field.ToString());
    }

    public virtual void TestSortedBytesDocValuesField()
    {
        SortedDocValuesField field = new SortedDocValuesField("foo", NewBytesRef("bar"));
        TrySetByteValue(field);
        field.SetBytesValue("fubar".GetBytes(Encoding.UTF8));
        field.SetBytesValue(NewBytesRef("baz"));
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(NewBytesRef("baz"), field.BinaryValue());
    }

    public virtual void TestBinaryDocValuesField()
    {
        BinaryDocValuesField field = new BinaryDocValuesField("foo", NewBytesRef("bar"));
        TrySetByteValue(field);
        field.SetBytesValue("fubar".GetBytes(Encoding.UTF8));
        field.SetBytesValue(NewBytesRef("baz"));
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(NewBytesRef("baz"), field.BinaryValue());
    }

    public virtual void TestStringField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new StringField("foo", "bar", Field.Store.NO),
            new StringField("foo", "bar", Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            TrySetFloatValue(field);
            TrySetLongValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            field.SetStringValue("baz");
            TrySetTokenStreamValue(field);
            AssertEquals("baz", field.StringValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals("baz", field.StoredValue().GetStringValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestBinaryStringField()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new StringField("foo", new BytesRef("bar"), Field.Store.NO),
            new StringField("foo", new BytesRef("bar"), Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            field.SetBytesValue("baz".GetBytes(Encoding.UTF8));
            AssertEquals(new BytesRef("baz"), field.BinaryValue());
            field.SetBytesValue(new BytesRef("baz"));
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            TrySetFloatValue(field);
            TrySetLongValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(new BytesRef("baz"), field.BinaryValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals(new BytesRef("baz"), field.StoredValue().GetBinaryValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestTextFieldString()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new TextField("foo", "bar", Field.Store.NO),
            new TextField("foo", "bar", Field.Store.YES)
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            TrySetBytesValue(field);
            TrySetBytesRefValue(field);
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            TrySetFloatValue(field);
            TrySetLongValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            field.SetStringValue("baz");
            TrySetTokenStreamValue(field);
            AssertEquals("baz", field.StringValue());
            if (field.FieldType().IsStored)
            {
                AssertEquals("baz", field.StoredValue().GetStringValue());
            }
            else
            {
                AssertNull(field.StoredValue());
            }
        }
    }

    public virtual void TestTextFieldReader()
    {
        Lucene.Document.Field field = new TextField("foo", new System.IO.StringReader("bar"));
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        field.SetReaderValue(new System.IO.StringReader("foobar"));
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertNotNull(field.ReaderValue());
        AssertNull(field.StoredValue());
    }

    public virtual void TestStoredFieldBytes()
    {
        Lucene.Document.Field[] fields = new Lucene.Document.Field[]
        {
            new StoredField("foo", "bar".GetBytes(Encoding.UTF8)),
            new StoredField("foo", "bar".GetBytes(Encoding.UTF8), 0, 3),
            new StoredField("foo", NewBytesRef("bar"))
        };
        foreach (Lucene.Document.Field field in fields)
        {
            TrySetByteValue(field);
            field.SetBytesValue("baz".GetBytes(Encoding.UTF8));
            field.SetBytesValue(NewBytesRef("baz"));
            TrySetDoubleValue(field);
            TrySetIntValue(field);
            TrySetFloatValue(field);
            TrySetLongValue(field);
            TrySetReaderValue(field);
            TrySetShortValue(field);
            TrySetStringValue(field);
            TrySetTokenStreamValue(field);
            AssertEquals(NewBytesRef("baz"), field.BinaryValue());
        }
    }

    public virtual void TestStoredFieldString()
    {
        Lucene.Document.Field field = new StoredField("foo", "bar");
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        field.SetStringValue("baz");
        TrySetTokenStreamValue(field);
        AssertEquals("baz", field.StringValue());
    }

    public virtual void TestStoredFieldInt()
    {
        Lucene.Document.Field field = new StoredField("foo", 1);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        field.SetIntValue(5);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(5, field.NumericValue().IntValue());
    }

    public virtual void TestStoredFieldDouble()
    {
        Lucene.Document.Field field = new StoredField("foo", 1D);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        field.SetDoubleValue(5D);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(5D, field.NumericValue().DoubleValue(), 0.0D);
    }

    public virtual void TestStoredFieldFloat()
    {
        Lucene.Document.Field field = new StoredField("foo", 1F);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        field.SetFloatValue(5F);
        TrySetLongValue(field);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(5F, field.NumericValue().FloatValue(), 0.0F);
    }

    public virtual void TestStoredFieldLong()
    {
        Lucene.Document.Field field = new StoredField("foo", 1L);
        TrySetByteValue(field);
        TrySetBytesValue(field);
        TrySetBytesRefValue(field);
        TrySetDoubleValue(field);
        TrySetIntValue(field);
        TrySetFloatValue(field);
        field.SetLongValue(5);
        TrySetReaderValue(field);
        TrySetShortValue(field);
        TrySetStringValue(field);
        TrySetTokenStreamValue(field);
        AssertEquals(5L, field.NumericValue().LongValue());
    }

    public virtual void TestIndexedBinaryField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        BytesRef br = NewBytesRef(new byte[5]);
        Lucene.Document.Field field = new StringField("binary", br, Field.Store.YES);
        AssertEquals(br, field.BinaryValue());
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        TopDocs hits = s.Search(new TermQuery(new Term("binary", br)), 1);
        AssertEquals(1, hits.totalHits.value);
        Lucene.Document.Document storedDoc = s.StoredFields().Document(hits.scoreDocs[0].doc);
        AssertEquals(br, storedDoc.GetField("binary").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestKnnVectorField()
    {
        if (Codec.GetDefault().GetName().Equals("SimpleText"))
        {
            return;
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            byte[] b = new byte[5];
            KnnByteVectorField field = new KnnByteVectorField("binary", b, VectorSimilarityFunction.EUCLIDEAN);
            AssertNull(field.BinaryValue());
            AssertArrayEquals(b, field.VectorValue());
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("bogus", new float[] { 1 }, (FieldType)(field.FieldType()))));
            float[] vector = new float[]
            {
                1,
                2
            };
            Lucene.Document.Field field2 = new KnnFloatVectorField("float", vector);
            AssertNull(field2.BinaryValue());
            doc.Add(field);
            doc.Add(field2);
            w.AddDocument(doc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                ByteVectorValues binary = r.Leaves()[0].Reader().GetByteVectorValues("binary");
                AssertEquals(1, binary.Size());
                KnnVectorValues.DocIndexIterator iterator = binary.GetEnumerator();
                AssertNotEquals(NO_MORE_DOCS, iterator.NextDoc());
                AssertNotNull(binary.VectorValue(0));
                AssertArrayEquals(b, binary.VectorValue(0));
                AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => binary.VectorValue(1)));
                FloatVectorValues floatValues = r.Leaves()[0].Reader().GetFloatVectorValues("float");
                AssertEquals(1, floatValues.Size());
                KnnVectorValues.DocIndexIterator iterator1 = floatValues.GetEnumerator();
                AssertNotEquals(NO_MORE_DOCS, iterator1.NextDoc());
                AssertEquals(vector.Length, floatValues.VectorValue(0).Length);
                AssertEquals(vector[0], floatValues.VectorValue(0)[0], 0);
                AssertEquals(NO_MORE_DOCS, iterator1.NextDoc());
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => floatValues.VectorValue(1)));
            }
        }
    }

    public virtual void TestKnnFieldZeroVectors()
    {
        float[] v = new float[5];
        ArgumentException zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("knnFloats", v, VectorSimilarityFunction.COSINE)));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
        FieldType fieldType = KnnFloatVectorField.CreateFieldType(5, VectorSimilarityFunction.COSINE);
        zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnFloatVectorField("knnFloats", v, fieldType)));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
        byte[] bv = new byte[5];
        zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnByteVectorField("knnBytes", bv, VectorSimilarityFunction.COSINE)));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
        FieldType byteFieldType = KnnByteVectorField.CreateFieldType(5, VectorSimilarityFunction.COSINE);
        zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KnnByteVectorField("knnBytes", bv, byteFieldType)));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
    }

    public virtual void TestKnnFieldSetVectorValueZeroVectors()
    {
        // Float vector field: setVectorValue with zero vector on COSINE field should fail
        KnnFloatVectorField floatField = new KnnFloatVectorField("knnFloats", new float[] { 1, 2, 3, 4, 5 }, VectorSimilarityFunction.COSINE);
        ArgumentException zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => floatField.SetVectorValue(new float[5])));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
        // Non-zero setVectorValue should succeed
        floatField.SetVectorValue(new float[] { 5, 4, 3, 2, 1 });
        // Byte vector field: setVectorValue with zero vector on COSINE field should fail
        KnnByteVectorField byteField = new KnnByteVectorField("knnBytes", new byte[] { 1, 2, 3, 4, 5 }, VectorSimilarityFunction.COSINE);
        zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => byteField.SetVectorValue(new byte[5])));
        AssertTrue(zeroError.GetMessage().Contains("zero vector not allowed"));
        // Non-zero setVectorValue should succeed
        byteField.SetVectorValue(new byte[] { 5, 4, 3, 2, 1 });
        // EUCLIDEAN fields should allow zero vectors via setVectorValue
        KnnFloatVectorField euclideanFloatField = new KnnFloatVectorField("knnFloatsEuc", new float[] { 1, 2, 3, 4, 5 }, VectorSimilarityFunction.EUCLIDEAN);
        euclideanFloatField.SetVectorValue(new float[5]);
        KnnByteVectorField euclideanByteField = new KnnByteVectorField("knnBytesEuc", new byte[] { 1, 2, 3, 4, 5 }, VectorSimilarityFunction.EUCLIDEAN);
        euclideanByteField.SetVectorValue(new byte[5]);
        // Float vector field: setVectorValue with NaN should fail
        KnnFloatVectorField nanField = new KnnFloatVectorField("knnFloatsNaN", new float[] { 1, 2, 3, 4, 5 }, VectorSimilarityFunction.EUCLIDEAN);
        ArgumentException nanError = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => nanField.SetVectorValue(new float[] { 1, 2, Float.NaN, 4, 5 })));
        AssertTrue(nanError.GetMessage().Contains("non-finite"));
    }

    public virtual void TestKnnFloat16FieldNonFinite()
    {
        short one = FloatUtils.FloatToFloat16(1F);
        short two = FloatUtils.FloatToFloat16(2F);
        short[] finite = new[] { one, two, FloatUtils.FloatToFloat16(3F) };

        // constructor rejects a non-finite (+Infinity) component
        ArgumentException ctorError = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new KnnFloat16VectorField("knnF16", new short[] { one, (short)0x7C00, two }, /* 0x7C00 = +Infinity */ VectorSimilarityFunction.EUCLIDEAN));
        AssertTrue(ctorError.GetMessage(), ctorError.GetMessage().Contains("non-finite"));

        // constructing with a finite vector succeeds
        KnnFloat16VectorField field = new KnnFloat16VectorField("knnF16", finite, VectorSimilarityFunction.EUCLIDEAN);

        // setVectorValue rejects NaN (0x7E00)
        ArgumentException nanError = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => field.SetVectorValue(new short[] { one, (short)0x7E00, two }));
        AssertTrue(nanError.GetMessage(), nanError.GetMessage().Contains("non-finite"));

        // setVectorValue with a finite vector succeeds
        field.SetVectorValue(new short[] { two, one, FloatUtils.FloatToFloat16(4F) });
    }

    public virtual void TestKnnFloat16FieldZeroVectors()
    {
        short zero = FloatUtils.FloatToFloat16(0F);
        short negZero = FloatUtils.FloatToFloat16(-0F);
        short[] zeroVector = new short[] { zero, negZero, zero };

        ArgumentException zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new KnnFloat16VectorField("knnF16", zeroVector, VectorSimilarityFunction.COSINE));
        AssertTrue(zeroError.GetMessage(), zeroError.GetMessage().Contains("zero vector not allowed"));

        KnnFloat16VectorField cosineField = new KnnFloat16VectorField("knnF16", new short[] { FloatUtils.FloatToFloat16(1F), zero, FloatUtils.FloatToFloat16(2F) }, VectorSimilarityFunction.COSINE);
        zeroError = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => cosineField.SetVectorValue(zeroVector));
        AssertTrue(zeroError.GetMessage(), zeroError.GetMessage().Contains("zero vector not allowed"));

        // non-COSINE fields allow zero vectors
        KnnFloat16VectorField euclideanField = new KnnFloat16VectorField("knnF16Euc", zeroVector, VectorSimilarityFunction.EUCLIDEAN);
        euclideanField.SetVectorValue(zeroVector);
    }

    public virtual void TestKnnFloat16QueryNonFinite()
    {
        short one = FloatUtils.FloatToFloat16(1F);

        // null target
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => new KnnFloat16VectorQuery("f", null, 1));

        // -Infinity (0xFC00) target
        ArgumentException infError = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new KnnFloat16VectorQuery("f", new short[] { one, unchecked((short)0xFC00) }, 1));
        AssertTrue(infError.GetMessage(), infError.GetMessage().Contains("non-finite"));

        // finite target constructs fine
        new KnnFloat16VectorQuery("f", new short[] { one, FloatUtils.FloatToFloat16(2F) }, 1);
    }

    private void TrySetByteValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetByteValue((byte)(10));
        }));
    }

    private void TrySetBytesValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetBytesValue(new byte[] { 5, 5 });
        }));
    }

    private void TrySetBytesRefValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetBytesValue(NewBytesRef("bogus"));
        }));
    }

    private void TrySetDoubleValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetDoubleValue(double.MaxValue);
        }));
    }

    private void TrySetIntValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetIntValue(int.MaxValue);
        }));
    }

    private void TrySetLongValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetLongValue(long.MaxValue);
        }));
    }

    private void TrySetFloatValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetFloatValue(float.MaxValue);
        }));
    }

    private void TrySetReaderValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetReaderValue(new System.IO.StringReader("BOO!"));
        }));
    }

    private void TrySetShortValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetShortValue(short.MaxValue);
        }));
    }

    private void TrySetStringValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetStringValue("BOO!");
        }));
    }

    private void TrySetTokenStreamValue(Lucene.Document.Field f)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.SetTokenStream(new CannedTokenStream(new Token("foo", 0, 3)));
        }));
    }

    public virtual void TestDisabledField()
    {
        // neither indexed nor stored
        FieldType ft = new FieldType();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene.Document.Field("name", "", ft)));
    }

    public virtual void TestTokenizedBinaryField()
    {
        FieldType ft = new FieldType();
        ft.SetTokenized(true);
        ft.SetIndexOptions(IndexOptions.DOCS);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene.Document.Field("name", new BytesRef(), ft)));
    }

    public virtual void TestOffsetsBinaryField()
    {
        FieldType ft = new FieldType();
        ft.SetTokenized(false);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene.Document.Field("name", new BytesRef(), ft)));
    }

    public virtual void TestTermVectorsOffsetsBinaryField()
    {
        FieldType ft = new FieldType();
        ft.SetTokenized(false);
        ft.SetStoreTermVectors(true);
        ft.SetStoreTermVectorOffsets(true);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene.Document.Field("name", new BytesRef(), ft)));
    }
}
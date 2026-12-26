using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Facet;

public abstract class MultiValuesSourceTestCase : LuceneTestCase
{
    protected static Directory dir;
    protected static IndexReader reader;
    protected static IndexSearcher searcher;

    [BeforeClass]
    public static void BeforeClass()
    {
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);

        int numDocs = RandomNumbers.RandomIntBetween(Random(), 100, 300);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();

            if (Random().NextInt(10) < 8)
            {
                doc.Add(new NumericDocValuesField("single_int", Random().NextInt()));
            }

            if (Random().NextInt(10) < 8)
            {
                doc.Add(new NumericDocValuesField("single_long", Random().NextLong()));
            }

            if (Random().NextInt(10) < 8)
            {
                doc.Add(new FloatDocValuesField("single_float", Random().NextFloat()));
            }

            if (Random().NextInt(10) < 8)
            {
                doc.Add(new DoubleDocValuesField("single_double", Random().NextDouble()));
            }

            int limit = RandomNumbers.RandomIntBetween(Random(), 0, 100);
            for (int j = 0; j < limit; j++)
            {
                doc.Add(new SortedNumericDocValuesField("multi_int", Random().NextInt()));
            }

            limit = RandomNumbers.RandomIntBetween(Random(), 0, 100);
            for (int j = 0; j < limit; j++)
            {
                doc.Add(new SortedNumericDocValuesField("multi_long", Random().NextLong()));
            }

            limit = RandomNumbers.RandomIntBetween(Random(), 0, 100);
            for (int j = 0; j < limit; j++)
            {
                doc.Add(new SortedNumericDocValuesField("multi_float", FloatUtils.FloatToRawIntBits(Random().NextFloat())));
            }

            limit = RandomNumbers.RandomIntBetween(Random(), 0, 100);
            for (int j = 0; j < limit; j++)
            {
                doc.Add(new SortedNumericDocValuesField("multi_double", BitConverter.DoubleToInt64Bits(Random().NextDouble())));
            }

            iw.AddDocument(doc);

            if (i % 100 == 0 && Random().NextBoolean())
            {
                iw.Commit();
            }
        }

        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
        dir.Dispose();
        searcher = null;
        reader = null;
        dir = null;
    }

    protected virtual void ValidateFieldBasedSource(NumericDocValues docValues, LongValues values, int maxDoc)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                AssertEquals(docValues.LongValue, values.LongValue());
            }
        }
    }

    protected virtual void ValidateFieldBasedSource(SortedNumericDocValues docValues, MultiLongValues values, int maxDoc)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                int valueCount = docValues.DocValueCount;
                AssertEquals(valueCount, values.ValueCount);
                for (int i = 0; i < valueCount; i++)
                {
                    AssertEquals(docValues.NextValue(), values.NextValue());
                }
            }
        }
    }

    protected virtual void ValidateFieldBasedSource(NumericDocValues docValues, DoubleValues values, int maxDoc)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                AssertEquals((double)docValues.LongValue, values.DoubleValue(), 0.00001);
            }
        }
    }

    protected virtual void ValidateFieldBasedSource(SortedNumericDocValues docValues, MultiDoubleValues values, int maxDoc)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                int valueCount = docValues.DocValueCount;
                AssertEquals(valueCount, values.ValueCount);
                for (int i = 0; i < valueCount; i++)
                {
                    AssertEquals((double)docValues.NextValue(), values.NextValue(), 0.00001);
                }
            }
        }
    }

    protected virtual void ValidateFieldBasedSource(NumericDocValues docValues, DoubleValues values, int maxDoc, bool useDoublePrecision)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                if (useDoublePrecision)
                {
                    long asLong = BitConverter.DoubleToInt64Bits(values.DoubleValue());
                    AssertEquals(docValues.LongValue, asLong);
                }
                else
                {
                    int asInt = FloatUtils.FloatToRawIntBits((float)values.DoubleValue());
                    AssertEquals((int)docValues.LongValue, asInt);
                }
            }
        }
    }

    protected virtual void ValidateFieldBasedSource(SortedNumericDocValues docValues, MultiDoubleValues values, int maxDoc, bool useDoublePrecision)
    {
        for (int doc = 0; doc < maxDoc; doc++)
        {
            bool hasValues = docValues.AdvanceExact(doc);
            AssertEquals(hasValues, values.AdvanceExact(doc));
            if (hasValues)
            {
                int valueCount = docValues.DocValueCount;
                AssertEquals(valueCount, values.ValueCount);
                for (int i = 0; i < valueCount; i++)
                {
                    if (useDoublePrecision)
                    {
                        long asLong = BitConverter.DoubleToInt64Bits(values.NextValue());
                        AssertEquals(docValues.NextValue(), asLong);
                    }
                    else
                    {
                        int asInt = FloatUtils.FloatToRawIntBits((float)values.NextValue());
                        AssertEquals(docValues.NextValue(), asInt);
                    }
                }
            }
        }
    }
}

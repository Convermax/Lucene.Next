using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Queries.Function;

public class TestDocValuesFieldSources : LuceneTestCase
{
    public virtual void Test(DocValuesType type)
    {
        Directory d = NewDirectory();
        IndexWriterConfig iwConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
        int nDocs = AtLeast(50);
        Field id = new NumericDocValuesField("id", 0);
        Field f;
        switch (type)
        {
            case DocValuesType.Binary:
                f = new BinaryDocValuesField("dv", new BytesRef());
                break;
            case DocValuesType.Sorted:
                f = new SortedDocValuesField("dv", new BytesRef());
                break;
            case DocValuesType.Numeric:
                f = new NumericDocValuesField("dv", 0);
                break;
            case DocValuesType.SortedNumeric:
                f = new SortedNumericDocValuesField("dv", 0);
                break;
            case DocValuesType.None:
            case DocValuesType.SortedSet:
            default:
                throw new InvalidOperationException();
        }

        Document document = new Document();
        document.Add(id);
        document.Add(f);
        object[] vals = new object[nDocs];
        RandomIndexWriter iw = new RandomIndexWriter(Random(), d, iwConfig);
        for (int i = 0; i < nDocs; ++i)
        {
            id.SetLongValue(i);
            switch (type)
            {
                case DocValuesType.Sorted:
                case DocValuesType.Binary:
                    do
                    {
                        vals[i] = TestUtil.RandomSimpleString(Random(), 20);
                    }
                    while (((string)vals[i]).IsEmpty());
                    f.SetBytesValue(new BytesRef((string)vals[i]));
                    break;
                case DocValuesType.Numeric:
                case DocValuesType.SortedNumeric:
                    int bitsPerValue = RandomNumbers.RandomIntBetween(Random(), 1, 31); // keep it an int
                    vals[i] = (long)Random().NextInt((int)PackedInts.MaxValue(bitsPerValue));
                    f.SetLongValue((long)vals[i]);
                    break;
                case DocValuesType.None:
                case DocValuesType.SortedSet:
                default:
                    throw new InvalidOperationException();
            }

            iw.AddDocument(document);
            if (Random().NextBoolean() && i % 10 == 9)
            {
                iw.Commit();
            }
        }

        iw.Dispose();
        DirectoryReader rd = DirectoryReader.Open(d);
        foreach (LeafReaderContext leave in rd.Leaves())
        {
            FunctionValues ids = new LongFieldSource("id").GetValues(null, leave);
            ValueSource vs;
            switch (type)
            {
                case DocValuesType.Binary:
                case DocValuesType.Sorted:
                    vs = new BytesRefFieldSource("dv");
                    break;
                case DocValuesType.Numeric:
                    vs = new LongFieldSource("dv");
                    break;
                case DocValuesType.SortedNumeric:
                    // Since we are not indexing multiple values, MIN and MAX should work the same way
                    vs = Random().NextBoolean() ? new MultiValuedLongFieldSource("dv", SortedNumericSelector.Type.Min) : new MultiValuedLongFieldSource("dv", SortedNumericSelector.Type.Max);
                    break;
                case DocValuesType.None:
                case DocValuesType.SortedSet:
                default:
                    throw new InvalidOperationException();
            }

            FunctionValues values = vs.GetValues(null, leave);
            BytesRefBuilder bytes = new BytesRefBuilder();
            for (int i = 0; i < leave.Reader().MaxDoc(); ++i)
            {
                AssertTrue(values.Exists(i));
                if (vs is BytesRefFieldSource)
                {
                    AssertTrue(values.ObjectVal(i) is string);
                }
                else if (vs is LongFieldSource)
                {
                    AssertTrue(values.ObjectVal(i) is long);
                    AssertTrue(values.BytesVal(i, bytes));
                }
                else
                {
                    throw new InvalidOperationException();
                }

                object expected = vals[ids.IntVal(i)];
                switch (type)
                {
                    case DocValuesType.Sorted:
                        // no exception
                        values.OrdVal(i);
                        AssertTrue(values.NumOrd() >= 1);
                        goto case DocValuesType.Binary;
                    case DocValuesType.Binary:
                        AssertEquals(expected, values.ObjectVal(i));
                        AssertEquals(expected, values.StrVal(i));
                        AssertEquals(expected, values.ObjectVal(i));
                        AssertEquals(expected, values.StrVal(i));
                        AssertTrue(values.BytesVal(i, bytes));
                        AssertEquals(new BytesRef((string)expected), bytes.Get());
                        break;
                    case DocValuesType.Numeric:
                    case DocValuesType.SortedNumeric:
                        AssertEquals(Convert.ToInt64(expected), values.LongVal(i));
                        break;
                    case DocValuesType.None:
                    case DocValuesType.SortedSet:
                    default:
                        throw new InvalidOperationException();
                }
            }
        }

        rd.Dispose();
        d.Dispose();
    }

    public virtual void Test()
    {
        foreach (DocValuesType type in Enum.GetValues<DocValuesType>())
        {
            if (type != DocValuesType.SortedSet && type != DocValuesType.None)
            {
                Test(type);
            }
        }
    }
}

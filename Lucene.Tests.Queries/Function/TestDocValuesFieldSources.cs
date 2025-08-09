using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Search.SortedNumericSelector;
using static Lucene.Index.DocValuesType;

namespace Lucene.Queries.Function;
public class TestDocValuesFieldSources : LuceneTestCase
{
    public virtual void Test(DocValuesType type)
    {
        Lucene.Store.Directory d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
        int nDocs = AtLeast(50);
        Lucene.Document.Field id = new NumericDocValuesField("id", 0);
        Lucene.Document.Field f;
        switch (type)
        {
            case BINARY:
                f = new BinaryDocValuesField("dv", new BytesRef());
                break;
            case SORTED:
                f = new SortedDocValuesField("dv", new BytesRef());
                break;
            case NUMERIC:
                f = new NumericDocValuesField("dv", 0);
                break;
            case SORTED_NUMERIC:
                f = new SortedNumericDocValuesField("dv", 0);
                break;
            case NONE:
            case SORTED_SET:
            default:
                throw new InvalidOperationException();
                break;
        }

        Lucene.Document.Document document = new Lucene.Document.Document();
        document.Add(id);
        document.Add(f);
        object[] vals = new object[nDocs];
        RandomIndexWriter iw = new RandomIndexWriter(Random(), d, iwConfig);
        for (int i = 0; i < nDocs; ++i)
        {
            id.SetLongValue(i);
            switch (type)
            {
                case SORTED:
                case BINARY:
                    do
                    {
                        vals[i] = TestUtil.RandomSimpleString(Random(), 20);
                    }
                    while (((string)(vals[i])).IsEmpty());
                    f.SetBytesValue(new BytesRef((string)(vals[i])));
                    break;
                case NUMERIC:
                case SORTED_NUMERIC:
                    int bitsPerValue = RandomNumbers.RandomIntBetween(Random(), 1, 31); // keep it an int
                    vals[i] = (long)(Random().NextInt((int)(PackedInts.MaxValue(bitsPerValue))));
                    f.SetLongValue((long)(vals[i]));
                    break;
                case NONE:
                case SORTED_SET:
                default:
                    throw new InvalidOperationException();
                    break;
            }

            iw.AddDocument(document);
            if (Random().NextBoolean() && i % 10 == 9)
            {
                iw.Commit();
            }
        }

        iw.Dispose();
        Lucene.Index.DirectoryReader rd = DirectoryReader.Open(d);
        foreach (LeafReaderContext leave in rd.Leaves())
        {
            FunctionValues ids = new LongFieldSource("id").GetValues(null, leave);
            ValueSource vs;
            switch (type)
            {
                case BINARY:
                case SORTED:
                    vs = new BytesRefFieldSource("dv");
                    break;
                case NUMERIC:
                    vs = new LongFieldSource("dv");
                    break;
                case SORTED_NUMERIC:
                    // Since we are not indexing multiple values, MIN and MAX should work the same way
                    vs = Random().NextBoolean() ? new MultiValuedLongFieldSource("dv", SortedNumericSelector.Type.MIN) : new MultiValuedLongFieldSource("dv", SortedNumericSelector.Type.MAX);
                    break;
                case NONE:
                case SORTED_SET:
                default:
                    throw new InvalidOperationException();
                    break;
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
                    case SORTED:
                        // no exception
                        values.OrdVal(i);
                        AssertTrue(values.NumOrd() >= 1);
                        goto case BINARY;
                    case BINARY:
                        AssertEquals(expected, values.ObjectVal(i));
                        AssertEquals(expected, values.StrVal(i));
                        AssertEquals(expected, values.ObjectVal(i));
                        AssertEquals(expected, values.StrVal(i));
                        AssertTrue(values.BytesVal(i, bytes));
                        AssertEquals(new BytesRef((string)(expected)), bytes.Get());
                        break;
                    case NUMERIC:
                    case SORTED_NUMERIC:
                        AssertEquals(((Number)(expected)).LongValue(), values.LongVal(i));
                        break;
                    case NONE:
                    case SORTED_SET:
                    default:
                        throw new InvalidOperationException();
                        break;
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
            if (type != DocValuesType.SORTED_SET && type != DocValuesType.NONE)
            {
                Test(type);
            }
        }
    }
}
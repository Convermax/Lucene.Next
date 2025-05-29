using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90DocValuesFormatVariableSkipInterval : BaseDocValuesFormatTestCase
{
    protected override Codec GetCodec()
    {
        // small interval size to test with many intervals
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(Random().NextInt(4, 16)));
    }

    public virtual void TestSkipIndexIntervalSize()
    {
        ArgumentException ex = ExpectThrows(typeof(ArgumentException), (() => new Lucene90DocValuesFormat(Random().NextInt(int.MinValue, 2))));
        AssertTrue(ex.GetMessage().Contains("skipIndexIntervalSize must be > 1"));
    }

    public virtual void TestSkipperAllEqualValue()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("dv", 0L));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                skipper.Advance(0);
                AssertEquals(0L, skipper.MinValue(0));
                AssertEquals(0L, skipper.MaxValue(0));
                AssertEquals(numDocs, skipper.DocCount(0));
                skipper.Advance(skipper.MaxDocID(0) + 1);
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    // break on different value
    public virtual void TestSkipperFewValuesSorted()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        bool reverse = Random().NextBoolean();
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, reverse)));
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int intervals = Random().NextInt(2, 10);
            int[] numDocs = new int[intervals];
            for (int i = 0; i < intervals; i++)
            {
                numDocs[i] = Random().NextInt(10) + 16;
                for (int j = 0; j < numDocs[i]; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("dv", i));
                    writer.AddDocument(doc);
                }
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(Arrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                if (reverse)
                {
                    for (int i = intervals - 1; i >= 0; i--)
                    {
                        AssertEquals(i, skipper.MinValue(0));
                        AssertEquals(i, skipper.MaxValue(0));
                        AssertEquals(numDocs[i], skipper.DocCount(0));
                        skipper.Advance(skipper.MaxDocID(0) + 1);
                    }
                }
                else
                {
                    for (int i = 0; i < intervals; i++)
                    {
                        AssertEquals(i, skipper.MinValue(0));
                        AssertEquals(i, skipper.MaxValue(0));
                        AssertEquals(numDocs[i], skipper.DocCount(0));
                        skipper.Advance(skipper.MaxDocID(0) + 1);
                    }
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    // break on empty doc values
    public virtual void TestSkipperAllEqualValueWithGaps()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG, false)));
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int gaps = Random().NextInt(2, 10);
            int[] numDocs = new int[gaps];
            long totaldocs = 0;
            for (int i = 0; i < gaps; i++)
            {
                numDocs[i] = Random().NextInt(10) + 16;
                for (int j = 0; j < numDocs[i]; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", totaldocs++));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(doc);
                }

                // add doc with empty "dv"
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("sort", totaldocs++));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(Arrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                for (int i = 0; i < gaps; i++)
                {
                    AssertEquals(0L, skipper.MinValue(0));
                    AssertEquals(0L, skipper.MaxValue(0));
                    AssertEquals(numDocs[i], skipper.DocCount(0));
                    skipper.Advance(skipper.MaxDocID(0) + 1);
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }

    // break on multi-values
    public virtual void TestSkipperAllEqualValueWithMultiValues()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG, false)));
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, config))
        {
            int gaps = Random().NextInt(2, 10);
            int[] numDocs = new int[gaps];
            long totaldocs = 0;
            for (int i = 0; i < gaps; i++)
            {
                int docs = Random().NextInt(10) + 16;
                numDocs[i] += docs;
                for (int j = 0; j < docs; j++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", totaldocs++));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(doc);
                }

                if (i != gaps - 1)
                {
                    // add doc with mutivalues
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", totaldocs++));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    doc.Add(SortedNumericDocValuesField.IndexedField("dv", 0L));
                    writer.AddDocument(doc);
                    numDocs[i + 1] = 1;
                }
            }

            writer.ForceMerge(1);
            using (IndexReader reader = writer.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                DocValuesSkipper skipper = reader.Leaves()[0].Reader().GetDocValuesSkipper("dv");
                AssertNotNull(skipper);
                AssertEquals(Arrays.Stream(numDocs).Sum(), skipper.DocCount());
                skipper.Advance(0);
                for (int i = 0; i < gaps; i++)
                {
                    AssertEquals(0L, skipper.MinValue(0));
                    AssertEquals(0L, skipper.MaxValue(0));
                    AssertEquals(numDocs[i], skipper.DocCount(0));
                    skipper.Advance(skipper.MaxDocID(0) + 1);
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, skipper.MinDocID(0));
            }
        }
    }
}
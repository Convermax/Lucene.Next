using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.NumericFieldStats;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestNumericFieldStats : LuceneTestCase
{
    private static Lucene.Document.Field NewCustomWidthPoint(string name, int numBytes, long value)
    {
        FieldType type = new FieldType();
        type.SetDimensions(1, numBytes);
        type.Freeze();
        byte[] packed = new byte[numBytes];
        for (int i = numBytes - 1; i >= 0; i--)
        {
            packed[i] = (byte)((value & 0xFF));
            value >>= 8;
        }

        packed[0] ^= (byte)(0x80);
        return new Lucene.Document.Field(name, new BytesRef(packed), type);
    }

    private static long MinValueForWidth(int numBytes)
    {
        return -(1L << (numBytes * 8 - 1));
    }

    private static long MaxValueForWidth(int numBytes)
    {
        return (1L << (numBytes * 8 - 1)) - 1;
    }

    public virtual void TestGetStatsWithAllByteWidths()
    {
        for (int numBytes = 1; numBytes <= sizeof(long) ; numBytes++)
        {
            long min = MinValueForWidth(numBytes);
            long max = MaxValueForWidth(numBytes);
            using (Lucene.Store.Directory dir = NewDirectory())
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                foreach (long value in new long[]
                {
                    min,
                    0,
                    max
                }

                )
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewCustomWidthPoint("field", numBytes, value));
                    w.AddDocument(doc);
                }

                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    Stats stats = NumericFieldStats.GetStats(reader, "field");
                    AssertNotNull("numBytes=" + numBytes, stats);
                    AssertEquals("numBytes=" + numBytes, min, stats.Min());
                    AssertEquals("numBytes=" + numBytes, max, stats.Max());
                    AssertEquals("numBytes=" + numBytes, 3, stats.DocCount());
                }
            }
        }
    }

    public virtual void TestGetStatsWithLongField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (long value in new long[]
            {
                10L,
                20L,
                30L
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new LongField("field", value, Field.Store.NO));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(10L, stats.Min());
                AssertEquals(30L, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsWithIntField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (int value in new int[]
            {
                -5,
                0,
                42
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new IntField("field", value, Field.Store.NO));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(-5L, stats.Min());
                AssertEquals(42L, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsFromDocValuesSkipper()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (long value in new long[]
            {
                100L,
                200L,
                300L
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(SortedNumericDocValuesField.IndexedField("field", value));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(100L, stats.Min());
                AssertEquals(300L, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsEmptyIndex()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                AssertNull(NumericFieldStats.GetStats(reader, "field"));
            }
        }
    }

    public virtual void TestGetStatsNonexistentField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongField("other_field", 42L, Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                AssertNull(NumericFieldStats.GetStats(reader, "field"));
            }
        }
    }

    public virtual void TestGetStatsDocValuesWithoutSkipIndex()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (long value in new long[]
            {
                10L,
                20L,
                30L
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new SortedNumericDocValuesField("field", value));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNull(stats);
            }
        }
    }

    public virtual void TestDocCountWithLongField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (long value in new long[]
            {
                10L,
                20L,
                30L
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new LongField("field", value, Field.Store.NO));
                w.AddDocument(doc);
            }

            w.AddDocument(new Lucene.Document.Document());
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(3, NumericFieldStats.GetStats(reader, "field").DocCount());
            }
        }
    }

    public virtual void TestDocCountFromDocValuesSkipper()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            foreach (long value in new long[]
            {
                10L,
                20L,
                30L
            }

            )
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(SortedNumericDocValuesField.IndexedField("field", value));
                w.AddDocument(doc);
            }

            w.AddDocument(new Lucene.Document.Document());
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(3, NumericFieldStats.GetStats(reader, "field").DocCount());
            }
        }
    }

    public virtual void TestGetStatsWithExtremeLongValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc1 = new Lucene.Document.Document();
            doc1.Add(new LongField("field", long.MinValue, Field.Store.NO));
            w.AddDocument(doc1);
            Lucene.Document.Document doc2 = new Lucene.Document.Document();
            doc2.Add(new LongField("field", long.MaxValue, Field.Store.NO));
            w.AddDocument(doc2);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(long.MinValue, stats.Min());
                AssertEquals(long.MaxValue, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsWithExtremeIntValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc1 = new Lucene.Document.Document();
            doc1.Add(new IntField("field", int.MinValue, Field.Store.NO));
            w.AddDocument(doc1);
            Lucene.Document.Document doc2 = new Lucene.Document.Document();
            doc2.Add(new IntField("field", int.MaxValue, Field.Store.NO));
            w.AddDocument(doc2);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(int.MinValue, stats.Min());
                AssertEquals(int.MaxValue, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsMultiValuedField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc1 = new Lucene.Document.Document();
            doc1.Add(SortedNumericDocValuesField.IndexedField("field", 5L));
            doc1.Add(SortedNumericDocValuesField.IndexedField("field", 50L));
            w.AddDocument(doc1);
            Lucene.Document.Document doc2 = new Lucene.Document.Document();
            doc2.Add(SortedNumericDocValuesField.IndexedField("field", 25L));
            w.AddDocument(doc2);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(5L, stats.Min());
                AssertEquals(50L, stats.Max());
            }
        }
    }

    public virtual void TestGetStatsMultipleSegments()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
            config.SetMergePolicy(NoMergePolicy.INSTANCE);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config))
            {
                Lucene.Document.Document doc1 = new Lucene.Document.Document();
                doc1.Add(new LongField("field", 100L, Field.Store.NO));
                w.AddDocument(doc1);
                w.Commit();
                Lucene.Document.Document doc2 = new Lucene.Document.Document();
                doc2.Add(new LongField("field", 50L, Field.Store.NO));
                w.AddDocument(doc2);
                w.Commit();
                Lucene.Document.Document doc3 = new Lucene.Document.Document();
                doc3.Add(new LongField("field", 200L, Field.Store.NO));
                w.AddDocument(doc3);
                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    AssertTrue(reader.Leaves().Count > 1);
                    Stats stats = NumericFieldStats.GetStats(reader, "field");
                    AssertNotNull(stats);
                    AssertEquals(50L, stats.Min());
                    AssertEquals(200L, stats.Max());
                    AssertEquals(3, stats.DocCount());
                }
            }
        }
    }

    public virtual void TestGetStatsWithSegmentsWithAndWithoutField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongField("field", 100L, Field.Store.NO));
            w.AddDocument(doc);
            w.Commit();
            w.AddDocument(new Lucene.Document.Document());
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                Stats stats = NumericFieldStats.GetStats(reader, "field");
                AssertNotNull(stats);
                AssertEquals(100L, stats.Min());
                AssertEquals(100L, stats.Max());
                AssertEquals(1, stats.DocCount());
            }
        }
    }

    public virtual void TestGetStatsReturnsNullForWidePointValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new InetAddressPoint("field", InetAddress.GetByName("192.168.0.1")));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                AssertNull(NumericFieldStats.GetStats(reader, "field"));
            }
        }
    }
}
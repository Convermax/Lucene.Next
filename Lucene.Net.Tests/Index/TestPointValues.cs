using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestPointValues : LuceneTestCase
{
    // Suddenly add points to an existing field:
    public virtual void TestUpgradeFieldToPoints()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("dim", "foo", Field.Store.NO));
        w.AddDocument(doc);
        w.Dispose();
        iwc = NewIndexWriterConfig();
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalDimChangeOneDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
        AssertEquals("Inconsistency of field data structures across documents for field [dim] of doc [0]." + " point dimension: expected '1', but it has '2'.", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalDimChangeTwoDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc2)));
        AssertEquals("Inconsistency of field data structures across documents for field [dim] of doc [1]." + " point dimension: expected '1', but it has '2'.", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalDimChangeTwoSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Commit();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc2)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=4 " + "to inconsistent dimensionCount=2, indexDimensionCount=2, numBytes=4", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalDimChangeTwoWriters()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddDocument(doc2)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=4 " + "to inconsistent dimensionCount=2, indexDimensionCount=2, numBytes=4", expected.GetMessage());
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalDimChangeViaAddIndexesDirectory()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        w2.AddDocument(doc);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddIndexes(dir)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=2, indexDimensionCount=2, numBytes=4 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(w2, dir, dir2);
    }

    public virtual void TestIllegalDimChangeViaAddIndexesCodecReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        w2.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddIndexes((CodecReader)(GetOnlyLeafReader(r)))));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=2, indexDimensionCount=2, numBytes=4 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(r, w2, dir, dir2);
    }

    public virtual void TestIllegalDimChangeViaAddIndexesSlowCodecReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
        w2.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => TestUtil.AddIndexesSlowly(w2, r)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=2, indexDimensionCount=2, numBytes=4 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(r, w2, dir, dir2);
    }

    public virtual void TestIllegalNumBytesChangeOneDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        doc.Add(new BinaryPoint("dim", new byte[6]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
        AssertEquals("Inconsistency of field data structures across documents for field [dim] of doc [0]." + " point num bytes: expected '4', but it has '6'.", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalNumBytesChangeTwoDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[6]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc2)));
        AssertEquals("Inconsistency of field data structures across documents for field [dim] of doc [1]." + " point num bytes: expected '4', but it has '6'.", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalNumBytesChangeTwoSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Commit();
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[6]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc2)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=4 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=6", expected.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalNumBytesChangeTwoWriters()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new BinaryPoint("dim", new byte[6]));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddDocument(doc2)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=4 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=6", expected.GetMessage());
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalNumBytesChangeViaAddIndexesDirectory()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[6]));
        w2.AddDocument(doc);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddIndexes(dir)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=6 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(w2, dir, dir2);
    }

    public virtual void TestIllegalNumBytesChangeViaAddIndexesCodecReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[6]));
        w2.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => w2.AddIndexes((CodecReader)(GetOnlyLeafReader(r)))));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=6 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(r, w2, dir, dir2);
    }

    public virtual void TestIllegalNumBytesChangeViaAddIndexesSlowCodecReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[4]));
        w.AddDocument(doc);
        w.Dispose();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryPoint("dim", new byte[6]));
        w2.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => TestUtil.AddIndexesSlowly(w2, r)));
        AssertEquals("cannot change field \"dim\" from points dimensionCount=1, indexDimensionCount=1, numBytes=6 " + "to inconsistent dimensionCount=1, indexDimensionCount=1, numBytes=4", expected.GetMessage());
        IOUtils.Dispose(r, w2, dir, dir2);
    }

    public virtual void TestIllegalTooManyBytes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        ExpectThrows(typeof(ArgumentException), (() => doc.Add(new BinaryPoint("dim", new byte[PointValues.MAX_NUM_BYTES + 1]))));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new IntPoint("dim", 17));
        w.AddDocument(doc2);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIllegalTooManyDimensions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        byte[][] values = new byte[PointValues.MAX_INDEX_DIMENSIONS + 1][];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = new byte[4];
        }

        ExpectThrows(typeof(ArgumentException), (() => doc.Add(new BinaryPoint("dim", values))));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(new IntPoint("dim", 17));
        w.AddDocument(doc2);
        w.Dispose();
        dir.Dispose();
    }

    // Write point values, one segment with Lucene84, another with SimpleText, then forceMerge with
    // SimpleText
    public virtual void TestDifferentCodecs1()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int", 1));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(Codec.ForName("SimpleText"));
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int", 1));
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    // Write point values, one segment with Lucene84, another with SimpleText, then forceMerge with
    // Lucene84
    public virtual void TestDifferentCodecs2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(Codec.ForName("SimpleText"));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int", 1));
        w.AddDocument(doc);
        w.Dispose();
        iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int", 1));
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidIntPointUsage()
    {
        IntPoint field = new IntPoint("field", 17, 42);
        ExpectThrows(typeof(ArgumentException), (() => field.SetIntValue(14)));
        ExpectThrows(typeof(InvalidOperationException), field.NumericValue());
    }

    public virtual void TestInvalidLongPointUsage()
    {
        LongPoint field = new LongPoint("field", 17, 42);
        ExpectThrows(typeof(ArgumentException), (() => field.SetLongValue(14)));
        ExpectThrows(typeof(InvalidOperationException), field.NumericValue());
    }

    public virtual void TestInvalidFloatPointUsage()
    {
        FloatPoint field = new FloatPoint("field", 17, 42);
        ExpectThrows(typeof(ArgumentException), (() => field.SetFloatValue(14)));
        ExpectThrows(typeof(InvalidOperationException), field.NumericValue());
    }

    public virtual void TestInvalidDoublePointUsage()
    {
        DoublePoint field = new DoublePoint("field", 17, 42);
        ExpectThrows(typeof(ArgumentException), (() => field.SetDoubleValue(14)));
        ExpectThrows(typeof(InvalidOperationException), field.NumericValue());
    }

    public virtual void TestTieBreakByDocID()
    {
        Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17));
        int numDocs = TEST_NIGHTLY ? 300000 : 3000;
        for (int i = 0; i < numDocs; i++)
        {
            w.AddDocument(doc);
            if (Random().NextInt(1000) == 17)
            {
                w.Commit();
            }
        }

        IndexReader r = DirectoryReader.Open(w);
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            PointValues points = ctx.Reader().GetPointValues("int");
            points.Intersect(new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        internal int lastDocID = -1;
        public void Visit(int docID)
        {
            if (docID < lastDocID)
            {
                Fail("docs out of order: docID=" + docID + " but lastDocID=" + lastDocID);
            }

            lastDocID = docID;
        }

        public void Visit(int docID, byte[] packedValue)
        {
            Visit(docID);
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            if (Random().NextBoolean())
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                return Relation.CELL_INSIDE_QUERY;
            }
        }
    }

    public virtual void TestDeleteAllPointDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        doc.Add(new IntPoint("int", 17));
        w.AddDocument(doc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        w.DeleteDocuments(new Term("id", "0"));
        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertNull(r.Leaves()[0].Reader().GetPointValues("int"));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointsFieldMissingFromOneSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        doc.Add(new IntPoint("int0", 0));
        w.AddDocument(doc);
        w.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int1", 17));
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparsePoints()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int numDocs = AtLeast(1000);
        int numFields = TestUtil.NextInt(Random(), 1, 10);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int[] fieldDocCounts = new int[numFields];
        int[] fieldSizes = new int[numFields];
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            for (int field = 0; field < numFields; field++)
            {
                string fieldName = "int" + field;
                if (Random().NextInt(100) == 17)
                {
                    doc.Add(new IntPoint(fieldName, Random().NextInt()));
                    fieldDocCounts[field]++;
                    fieldSizes[field]++;
                    if (Random().NextInt(10) == 5)
                    {
                        // add same field again!
                        doc.Add(new IntPoint(fieldName, Random().NextInt()));
                        fieldSizes[field]++;
                    }
                }
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        for (int field = 0; field < numFields; field++)
        {
            int docCount = 0;
            int size = 0;
            string fieldName = "int" + field;
            foreach (LeafReaderContext ctx in r.Leaves())
            {
                PointValues points = ctx.Reader().GetPointValues(fieldName);
                if (points != null)
                {
                    docCount += points.GetDocCount();
                    size += points.Count();
                }
            }

            AssertEquals(fieldDocCounts[field], docCount);
            AssertEquals(fieldSizes[field], size);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCheckIndexIncludesPoints()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int1", 17));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("int1", 44));
        doc.Add(new IntPoint("int2", -17));
        w.AddDocument(doc);
        w.Dispose();
        System.IO.MemoryStream output = new System.IO.MemoryStream();
        CheckIndex.Status status = TestUtil.CheckIndex(dir, CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS, true, true, output);
        AssertEquals(1, status.segmentInfos.Count);
        CheckIndex.Status.SegmentInfoStatus segStatus = status.segmentInfos[0];
        // total 3 point values were index:
        AssertEquals(3, segStatus.pointsStatus.totalValuePoints);
        // ... across 2 fields:
        AssertEquals(2, segStatus.pointsStatus.totalValueFields);
        // Make sure CheckIndex in fact declares that it is testing points!
        AssertTrue(output.ToString(UTF_8).Contains("test: points..."));
        dir.Dispose();
    }

    public virtual void TestMergedStatsEmptyReader()
    {
        IndexReader reader = new MultiReader();
        AssertNull(PointValues.GetMinPackedValue(reader, "field"));
        AssertNull(PointValues.GetMaxPackedValue(reader, "field"));
        AssertEquals(0, PointValues.GetDocCount(reader, "field"));
        AssertEquals(0, PointValues.Size(reader, "field"));
    }

    public virtual void TestMergedStatsOneSegmentWithoutPoints()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null).SetMergePolicy(NoMergePolicy.INSTANCE));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        DirectoryReader.Open(w).Dispose();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("field", int.MinValue));
        w.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(w);
        AssertArrayEquals(new byte[4], PointValues.GetMinPackedValue(reader, "field"));
        AssertArrayEquals(new byte[4], PointValues.GetMaxPackedValue(reader, "field"));
        AssertEquals(1, PointValues.GetDocCount(reader, "field"));
        AssertEquals(1, PointValues.Size(reader, "field"));
        AssertNull(PointValues.GetMinPackedValue(reader, "field2"));
        AssertNull(PointValues.GetMaxPackedValue(reader, "field2"));
        AssertEquals(0, PointValues.GetDocCount(reader, "field2"));
        AssertEquals(0, PointValues.Size(reader, "field2"));
    }

    public virtual void TestMergedStatsAllPointsDeleted()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("field", int.MinValue));
        doc.Add(new StringField("delete", "yes", Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.DeleteDocuments(new Term("delete", "yes"));
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        AssertNull(PointValues.GetMinPackedValue(reader, "field"));
        AssertNull(PointValues.GetMaxPackedValue(reader, "field"));
        AssertEquals(0, PointValues.GetDocCount(reader, "field"));
        AssertEquals(0, PointValues.Size(reader, "field"));
    }

    public virtual void TestMergedStats()
    {
        int iters = AtLeast(3);
        for (int iter = 0; iter < iters; ++iter)
        {
            DoTestMergedStats();
        }
    }

    private static byte[][] RandomBinaryValue(int numDims, int numBytesPerDim)
    {
        byte[][] bytes = new byte[numDims][];
        for (int i = 0; i < numDims; ++i)
        {
            bytes[i] = new byte[numBytesPerDim];
            Random().NextBytes(bytes[i]);
        }

        return bytes;
    }

    private void DoTestMergedStats()
    {
        int numDims = TestUtil.NextInt(Random(), 1, 8);
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 16);
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
        int numDocs = TestUtil.NextInt(Random(), 10, 20);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numPoints = Random().NextInt(3);
            for (int j = 0; j < numPoints; ++j)
            {
                doc.Add(new BinaryPoint("field", RandomBinaryValue(numDims, numBytesPerDim)));
            }

            w.AddDocument(doc);
            if (Random().NextBoolean())
            {
                DirectoryReader.Open(w).Dispose();
            }
        }

        IndexReader reader1 = DirectoryReader.Open(w);
        w.ForceMerge(1);
        IndexReader reader2 = DirectoryReader.Open(w);
        PointValues expected = GetOnlyLeafReader(reader2).GetPointValues("field");
        if (expected == null)
        {
            AssertNull(PointValues.GetMinPackedValue(reader1, "field"));
            AssertNull(PointValues.GetMaxPackedValue(reader1, "field"));
            AssertEquals(0, PointValues.GetDocCount(reader1, "field"));
            AssertEquals(0, PointValues.Size(reader1, "field"));
        }
        else
        {
            AssertArrayEquals(expected.GetMinPackedValue(), PointValues.GetMinPackedValue(reader1, "field"));
            AssertArrayEquals(expected.GetMaxPackedValue(), PointValues.GetMaxPackedValue(reader1, "field"));
            AssertEquals(expected.GetDocCount(), PointValues.GetDocCount(reader1, "field"));
            AssertEquals(expected.Count, PointValues.Size(reader1, "field"));
        }

        IOUtils.Dispose(w, reader1, reader2, dir);
    }
}

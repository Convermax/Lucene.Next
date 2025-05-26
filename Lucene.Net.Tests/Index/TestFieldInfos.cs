using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestFieldInfos : LuceneTestCase
{
    public virtual void TestFieldInfos()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        for (int i = 0; i < 15; i++)
        {
            d1.Add(new StringField("f" + i, "v" + i, Field.Store.YES));
        }

        writer.AddDocument(d1);
        writer.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(new StringField("f0", "v0", Field.Store.YES));
        d2.Add(new StringField("f15", "v15", Field.Store.YES));
        d2.Add(new StringField("f16", "v16", Field.Store.YES));
        writer.AddDocument(d2);
        writer.Commit();
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        writer.AddDocument(d3);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count);
        FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
        FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.Info(1));
        FieldInfos fis3 = IndexWriter.ReadFieldInfos(sis.Info(2));
        // testing dense FieldInfos
        IEnumerator<FieldInfo> it = fis1.GetEnumerator();
        int i = 0;
        while (it.HasNext())
        {
            FieldInfo fi = it.Next();
            AssertEquals(i, fi.number);
            AssertEquals("f" + i, fi.name);
            // lookup by number
            AssertEquals("f" + i, fis1.FieldInfo(i).name);
            // lookup by name
            AssertEquals("f" + i, fis1.FieldInfo("f" + i).name);
            i++;
        }

        // testing sparse FieldInfos
        // lookup by number
        AssertEquals("f0", fis2.FieldInfo(0).name);
        // lookup by name
        AssertEquals("f0", fis2.FieldInfo("f0").name);
        AssertNull(fis2.FieldInfo(1));
        AssertNull(fis2.FieldInfo("f1"));
        AssertEquals("f15", fis2.FieldInfo(15).name);
        AssertEquals("f15", fis2.FieldInfo("f15").name);
        AssertEquals("f16", fis2.FieldInfo(16).name);
        AssertEquals("f16", fis2.FieldInfo("f16").name);
        // testing empty FieldInfos
        // lookup by number
        AssertNull(fis3.FieldInfo(0));
        // lookup by name
        AssertNull(fis3.FieldInfo("f0"));
        AssertEquals(0, fis3.Count);
        IEnumerator<FieldInfo> it3 = fis3.GetEnumerator();
        AssertFalse(it3.HasNext());
        dir.Dispose();
    }

    public virtual void TestFieldAttributes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        FieldType type1 = new FieldType();
        type1.SetStored(true);
        type1.PutAttribute("testKey1", "testValue1");
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(new Org.Apache.Lucene.Document.Field("f1", "v1", type1));
        FieldType type2 = new FieldType(type1);
        // changing the value after copying shouldn't impact the original type1
        type2.PutAttribute("testKey1", "testValue2");
        writer.AddDocument(d1);
        writer.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        type1.PutAttribute("testKey1", "testValueX");
        type1.PutAttribute("testKey2", "testValue2");
        d2.Add(new Org.Apache.Lucene.Document.Field("f1", "v2", type1));
        d2.Add(new Org.Apache.Lucene.Document.Field("f2", "v2", type2));
        writer.AddDocument(d2);
        writer.Commit();
        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos fis = FieldInfos.GetMergedFieldInfos(reader);
        AssertEquals(fis.Count, 2);
        IEnumerator<FieldInfo> it = fis.GetEnumerator();
        while (it.HasNext())
        {
            FieldInfo fi = it.Next();
            switch (fi.name)
            {
                case "f1":
                    // testKey1 can point to either testValue1 or testValueX based on the order
                    // of merge, but we see textValueX winning here since segment_2 is merged on segment_1.
                    AssertEquals("testValueX", fi.GetAttribute("testKey1"));
                    AssertEquals("testValue2", fi.GetAttribute("testKey2"));
                    break;
                case "f2":
                    AssertEquals("testValue2", fi.GetAttribute("testKey1"));
                    break;
                default:
                    Fail("Unknown field");
                    break;
            }
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestFieldAttributesSingleSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        FieldType type1 = new FieldType();
        type1.SetStored(true);
        type1.PutAttribute("att1", "attdoc1");
        d1.Add(new Org.Apache.Lucene.Document.Field("f1", "v1", type1));
        // add field with the same name and an extra attribute
        type1.PutAttribute("att2", "attdoc1");
        d1.Add(new Org.Apache.Lucene.Document.Field("f1", "v1", type1));
        writer.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        type1.PutAttribute("att1", "attdoc2");
        type1.PutAttribute("att2", "attdoc2");
        type1.PutAttribute("att3", "attdoc2");
        FieldType type2 = new FieldType();
        type2.SetStored(true);
        type2.PutAttribute("att4", "attdoc2");
        d2.Add(new Org.Apache.Lucene.Document.Field("f1", "v2", type1));
        d2.Add(new Org.Apache.Lucene.Document.Field("f2", "v2", type2));
        writer.AddDocument(d2);
        writer.Commit();
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos fis = FieldInfos.GetMergedFieldInfos(reader);
        // test that attributes for f1 are introduced by d1,
        // and not modified by d2
        FieldInfo fi1 = fis.FieldInfo("f1");
        AssertEquals("attdoc1", fi1.GetAttribute("att1"));
        AssertEquals("attdoc1", fi1.GetAttribute("att2"));
        AssertNull(fi1.GetAttribute("att3"));
        // test that attributes for f2 are introduced by d2
        FieldInfo fi2 = fis.FieldInfo("f2");
        AssertEquals("attdoc2", fi2.GetAttribute("att4"));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergedFieldInfos_empty()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos actual = FieldInfos.GetMergedFieldInfos(reader);
        AssertSame(FieldInfos.EMPTY, actual);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergedFieldInfos_singleLeaf()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(new StringField("f1", "v1", Field.Store.YES));
        writer.AddDocument(d1);
        writer.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(new StringField("f2", "v2", Field.Store.YES));
        writer.AddDocument(d2);
        writer.Commit();
        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos actual = FieldInfos.GetMergedFieldInfos(reader);
        FieldInfos expected = reader.Leaves()[0].Reader().GetFieldInfos();
        AssertEquals(1, reader.Leaves().Count);
        AssertSame(expected, actual);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestFieldNumbersAutoIncrement()
    {
        FieldInfos.FieldNumbers fieldNumbers = new FieldInfos.FieldNumbers("softDeletes", "parentDoc");
        for (int i = 0; i < 10; i++)
        {
            fieldNumbers.AddOrGet(new FieldInfo("field" + i, -1, false, false, false, IndexOptions.NONE, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false));
        }

        int idx = fieldNumbers.AddOrGet(new FieldInfo("EleventhField", -1, false, false, false, IndexOptions.NONE, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false));
        AssertEquals("Field numbers 0 through 9 were allocated", 10, idx);
        fieldNumbers.Clear();
        idx = fieldNumbers.AddOrGet(new FieldInfo("PostClearField", -1, false, false, false, IndexOptions.NONE, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false));
        AssertEquals("Field numbers should reset after clear()", 0, idx);
    }
}
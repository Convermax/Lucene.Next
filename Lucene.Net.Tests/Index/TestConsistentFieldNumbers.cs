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
public class TestConsistentFieldNumbers : LuceneTestCase
{
    public virtual void TestSameFieldNumbersAcrossSegments()
    {
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
            Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
            d1.Add(new TextField("f1", "first field", Field.Store.YES));
            d1.Add(new TextField("f2", "second field", Field.Store.YES));
            writer.AddDocument(d1);
            if (i == 1)
            {
                writer.Dispose();
                writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
            }
            else
            {
                writer.Commit();
            }

            Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
            d2.Add(new TextField("f2", "second field", Field.Store.NO));
            d2.Add(new TextField("f1", "first field", Field.Store.YES));
            d2.Add(new TextField("f3", "third field", Field.Store.NO));
            d2.Add(new TextField("f4", "fourth field", Field.Store.NO));
            writer.AddDocument(d2);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(2, sis.Count);
            FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
            FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.Info(1));
            AssertEquals("f1", fis1.FieldInfo(0).name);
            AssertEquals("f2", fis1.FieldInfo(1).name);
            AssertEquals("f1", fis2.FieldInfo(0).name);
            AssertEquals("f2", fis2.FieldInfo(1).name);
            AssertEquals("f3", fis2.FieldInfo(2).name);
            AssertEquals("f4", fis2.FieldInfo(3).name);
            writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            writer.ForceMerge(1);
            writer.Dispose();
            sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Count);
            FieldInfos fis3 = IndexWriter.ReadFieldInfos(sis.Info(0));
            AssertEquals("f1", fis3.FieldInfo(0).name);
            AssertEquals("f2", fis3.FieldInfo(1).name);
            AssertEquals("f3", fis3.FieldInfo(2).name);
            AssertEquals("f4", fis3.FieldInfo(3).name);
            dir.Dispose();
        }
    }

    public virtual void TestAddIndexes()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(new TextField("f1", "first field", Field.Store.YES));
        d1.Add(new TextField("f2", "second field", Field.Store.YES));
        writer.AddDocument(d1);
        writer.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(new TextField("f2", "second field", Field.Store.YES));
        d2.Add(new TextField("f1", "first field", Field.Store.YES));
        d2.Add(new TextField("f3", "third field", Field.Store.YES));
        d2.Add(new TextField("f4", "fourth field", Field.Store.YES));
        writer.AddDocument(d2);
        writer.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
        writer.AddIndexes(dir2);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir1);
        AssertEquals(2, sis.Count);
        FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
        FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.Info(1));
        AssertEquals("f1", fis1.FieldInfo(0).name);
        AssertEquals("f2", fis1.FieldInfo(1).name);
        // make sure the ordering of the "external" segment is preserved
        AssertEquals("f2", fis2.FieldInfo(0).name);
        AssertEquals("f1", fis2.FieldInfo(1).name);
        AssertEquals("f3", fis2.FieldInfo(2).name);
        AssertEquals("f4", fis2.FieldInfo(3).name);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestFieldNumberGaps()
    {
        int numIters = AtLeast(13);
        for (int i = 0; i < numIters; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            {
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new TextField("f1", "d1 first field", Field.Store.YES));
                d.Add(new TextField("f2", "d1 second field", Field.Store.YES));
                writer.AddDocument(d);
                writer.Dispose();
                SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(1, sis.Count);
                FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
                AssertEquals("f1", fis1.FieldInfo(0).name);
                AssertEquals("f2", fis1.FieldInfo(1).name);
            }

            {
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new TextField("f1", "d2 first field", Field.Store.YES));
                d.Add(new StoredField("f3", new byte[] { 1, 2, 3 }));
                writer.AddDocument(d);
                writer.Dispose();
                SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(2, sis.Count);
                FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
                FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.Info(1));
                AssertEquals("f1", fis1.FieldInfo(0).name);
                AssertEquals("f2", fis1.FieldInfo(1).name);
                AssertEquals("f1", fis2.FieldInfo(0).name);
                AssertNull(fis2.FieldInfo(1));
                AssertEquals("f3", fis2.FieldInfo(2).name);
            }

            {
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(new TextField("f1", "d3 first field", Field.Store.YES));
                d.Add(new TextField("f2", "d3 second field", Field.Store.YES));
                d.Add(new StoredField("f3", new byte[] { 1, 2, 3, 4, 5 }));
                writer.AddDocument(d);
                writer.Dispose();
                SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(3, sis.Count);
                FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
                FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.Info(1));
                FieldInfos fis3 = IndexWriter.ReadFieldInfos(sis.Info(2));
                AssertEquals("f1", fis1.FieldInfo(0).name);
                AssertEquals("f2", fis1.FieldInfo(1).name);
                AssertEquals("f1", fis2.FieldInfo(0).name);
                AssertNull(fis2.FieldInfo(1));
                AssertEquals("f3", fis2.FieldInfo(2).name);
                AssertEquals("f1", fis3.FieldInfo(0).name);
                AssertEquals("f2", fis3.FieldInfo(1).name);
                AssertEquals("f3", fis3.FieldInfo(2).name);
            }

            {
                Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE));
                writer.DeleteDocuments(new Term("f1", "d1"));
                // nuke the first segment entirely so that the segment with gaps is
                // loaded first!
                writer.ForceMergeDeletes();
                writer.Dispose();
            }

            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new LogByteSizeMergePolicy()).SetInfoStream(new FailOnNonBulkMergesInfoStream()));
            writer.ForceMerge(1);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Count);
            FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.Info(0));
            AssertEquals("f1", fis1.FieldInfo(0).name);
            AssertEquals("f2", fis1.FieldInfo(1).name);
            AssertEquals("f3", fis1.FieldInfo(2).name);
            dir.Dispose();
        }
    }

    public virtual void TestManyFields()
    {
        int NUM_DOCS = AtLeast(200);
        int MAX_FIELDS = AtLeast(50);
        int[][] docs = new int[NUM_DOCS][4];
        for (int i = 0; i < docs.Length; i++)
        {
            for (int j = 0; j < docs[i].Length; j++)
            {
                docs[i][j] = Random().NextInt(MAX_FIELDS);
            }
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < NUM_DOCS; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < docs[i].Length; j++)
            {
                d.Add(GetField(docs[i][j]));
            }

            writer.AddDocument(d);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        foreach (SegmentCommitInfo si in sis)
        {
            FieldInfos fis = IndexWriter.ReadFieldInfos(si);
            foreach (FieldInfo fi in fis)
            {
                Org.Apache.Lucene.Document.Field expected = GetField(int.Parse(fi.name));
                AssertEquals(expected.FieldType().IndexOptions(), fi.GetIndexOptions());
                AssertEquals(expected.FieldType().StoreTermVectors(), fi.HasTermVectors());
            }
        }

        dir.Dispose();
    }

    private Org.Apache.Lucene.Document.Field GetField(int number)
    {
        int mode = number % 16;
        string fieldName = "" + number;
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        FieldType customType2 = new FieldType(TextField.TYPE_STORED);
        customType2.SetTokenized(false);
        FieldType customType3 = new FieldType(TextField.TYPE_NOT_STORED);
        customType3.SetTokenized(false);
        FieldType customType4 = new FieldType(TextField.TYPE_NOT_STORED);
        customType4.SetTokenized(false);
        customType4.SetStoreTermVectors(true);
        customType4.SetStoreTermVectorOffsets(true);
        FieldType customType5 = new FieldType(TextField.TYPE_NOT_STORED);
        customType5.SetStoreTermVectors(true);
        customType5.SetStoreTermVectorOffsets(true);
        FieldType customType6 = new FieldType(TextField.TYPE_STORED);
        customType6.SetTokenized(false);
        customType6.SetStoreTermVectors(true);
        customType6.SetStoreTermVectorOffsets(true);
        FieldType customType7 = new FieldType(TextField.TYPE_NOT_STORED);
        customType7.SetTokenized(false);
        customType7.SetStoreTermVectors(true);
        customType7.SetStoreTermVectorOffsets(true);
        FieldType customType8 = new FieldType(TextField.TYPE_STORED);
        customType8.SetTokenized(false);
        customType8.SetStoreTermVectors(true);
        customType8.SetStoreTermVectorPositions(true);
        FieldType customType9 = new FieldType(TextField.TYPE_NOT_STORED);
        customType9.SetStoreTermVectors(true);
        customType9.SetStoreTermVectorPositions(true);
        FieldType customType10 = new FieldType(TextField.TYPE_STORED);
        customType10.SetTokenized(false);
        customType10.SetStoreTermVectors(true);
        customType10.SetStoreTermVectorPositions(true);
        FieldType customType11 = new FieldType(TextField.TYPE_NOT_STORED);
        customType11.SetTokenized(false);
        customType11.SetStoreTermVectors(true);
        customType11.SetStoreTermVectorPositions(true);
        FieldType customType12 = new FieldType(TextField.TYPE_STORED);
        customType12.SetStoreTermVectors(true);
        customType12.SetStoreTermVectorOffsets(true);
        customType12.SetStoreTermVectorPositions(true);
        FieldType customType13 = new FieldType(TextField.TYPE_NOT_STORED);
        customType13.SetStoreTermVectors(true);
        customType13.SetStoreTermVectorOffsets(true);
        customType13.SetStoreTermVectorPositions(true);
        FieldType customType14 = new FieldType(TextField.TYPE_STORED);
        customType14.SetTokenized(false);
        customType14.SetStoreTermVectors(true);
        customType14.SetStoreTermVectorOffsets(true);
        customType14.SetStoreTermVectorPositions(true);
        FieldType customType15 = new FieldType(TextField.TYPE_NOT_STORED);
        customType15.SetTokenized(false);
        customType15.SetStoreTermVectors(true);
        customType15.SetStoreTermVectorOffsets(true);
        customType15.SetStoreTermVectorPositions(true);
        switch (mode)
        {
            case 0:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType);
            case 1:
                return new TextField(fieldName, "some text", Field.Store.NO);
            case 2:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType2);
            case 3:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType3);
            case 4:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType4);
            case 5:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType5);
            case 6:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType6);
            case 7:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType7);
            case 8:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType8);
            case 9:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType9);
            case 10:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType10);
            case 11:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType11);
            case 12:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType12);
            case 13:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType13);
            case 14:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType14);
            case 15:
                return new Org.Apache.Lucene.Document.Field(fieldName, "some text", customType15);
            default:
                return null;
                break;
        }
    }
}
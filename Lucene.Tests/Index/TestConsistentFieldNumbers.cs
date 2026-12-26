using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestConsistentFieldNumbers : LuceneTestCase
{
    public virtual void TestSameFieldNumbersAcrossSegments()
    {
        for (int i = 0; i < 2; i++)
        {
            Directory dir = NewDirectory();
            IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
            Document d1 = new Document();
            d1.Add(new TextField("f1", "first field", Field.Store.Yes));
            d1.Add(new TextField("f2", "second field", Field.Store.Yes));
            writer.AddDocument(d1);
            if (i == 1)
            {
                writer.Dispose();
                writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
            }
            else
            {
                writer.Commit();
            }

            Document d2 = new Document();
            d2.Add(new TextField("f2", "second field", Field.Store.No));
            d2.Add(new TextField("f1", "first field", Field.Store.Yes));
            d2.Add(new TextField("f3", "third field", Field.Store.No));
            d2.Add(new TextField("f4", "fourth field", Field.Store.No));
            writer.AddDocument(d2);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(2, sis.Count);
            FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.GetInfo(0));
            FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.GetInfo(1));
            AssertEquals("f1", fis1.GetFieldInfo(0).Name);
            AssertEquals("f2", fis1.GetFieldInfo(1).Name);
            AssertEquals("f1", fis2.GetFieldInfo(0).Name);
            AssertEquals("f2", fis2.GetFieldInfo(1).Name);
            AssertEquals("f3", fis2.GetFieldInfo(2).Name);
            AssertEquals("f4", fis2.GetFieldInfo(3).Name);
            writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
            writer.ForceMerge(1);
            writer.Dispose();
            sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Count);
            FieldInfos fis3 = IndexWriter.ReadFieldInfos(sis.GetInfo(0));
            AssertEquals("f1", fis3.GetFieldInfo(0).Name);
            AssertEquals("f2", fis3.GetFieldInfo(1).Name);
            AssertEquals("f3", fis3.GetFieldInfo(2).Name);
            AssertEquals("f4", fis3.GetFieldInfo(3).Name);
            dir.Dispose();
        }
    }

    public virtual void TestAddIndexes()
    {
        Directory dir1 = NewDirectory();
        Directory dir2 = NewDirectory();
        IndexWriter writer = new IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document d1 = new Document();
        d1.Add(new TextField("f1", "first field", Field.Store.Yes));
        d1.Add(new TextField("f2", "second field", Field.Store.Yes));
        writer.AddDocument(d1);
        writer.Dispose();
        writer = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document d2 = new Document();
        d2.Add(new TextField("f2", "second field", Field.Store.Yes));
        d2.Add(new TextField("f1", "first field", Field.Store.Yes));
        d2.Add(new TextField("f3", "third field", Field.Store.Yes));
        d2.Add(new TextField("f4", "fourth field", Field.Store.Yes));
        writer.AddDocument(d2);
        writer.Dispose();
        writer = new IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        writer.AddIndexes(dir2);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir1);
        AssertEquals(2, sis.Count);
        FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.GetInfo(0));
        FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.GetInfo(1));
        AssertEquals("f1", fis1.GetFieldInfo(0).Name);
        AssertEquals("f2", fis1.GetFieldInfo(1).Name);
        // make sure the ordering of the "external" segment is preserved
        AssertEquals("f2", fis2.GetFieldInfo(0).Name);
        AssertEquals("f1", fis2.GetFieldInfo(1).Name);
        AssertEquals("f3", fis2.GetFieldInfo(2).Name);
        AssertEquals("f4", fis2.GetFieldInfo(3).Name);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestFieldNumberGaps()
    {
        int numIters = AtLeast(13);
        for (int i = 0; i < numIters; i++)
        {
            Directory dir = NewDirectory();
            {
                IndexWriter subwriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
                Document d = new Document();
                d.Add(new TextField("f1", "d1 first field", Field.Store.Yes));
                d.Add(new TextField("f2", "d1 second field", Field.Store.Yes));
                subwriter.AddDocument(d);
                subwriter.Dispose();
                SegmentInfos subsis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(1, subsis.Count());
                FieldInfos subfis1 = IndexWriter.ReadFieldInfos(subsis.GetInfo(0));
                AssertEquals("f1", subfis1.GetFieldInfo(0).Name);
                AssertEquals("f2", subfis1.GetFieldInfo(1).Name);
            }

            {
                IndexWriter subwriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
                Document d = new Document();
                d.Add(new TextField("f1", "d2 first field", Field.Store.Yes));
                d.Add(new StoredField("f3", new byte[] { 1, 2, 3 }));
                subwriter.AddDocument(d);
                subwriter.Dispose();
                SegmentInfos subsis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(2, subsis.Count());
                FieldInfos subfis1 = IndexWriter.ReadFieldInfos(subsis.GetInfo(0));
                FieldInfos fis2 = IndexWriter.ReadFieldInfos(subsis.GetInfo(1));
                AssertEquals("f1", subfis1.GetFieldInfo(0).Name);
                AssertEquals("f2", subfis1.GetFieldInfo(1).Name);
                AssertEquals("f1", fis2.GetFieldInfo(0).Name);
                AssertNull(fis2.GetFieldInfo(1));
                AssertEquals("f3", fis2.GetFieldInfo(2).Name);
            }

            {
                IndexWriter subwriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
                Document d = new Document();
                d.Add(new TextField("f1", "d3 first field", Field.Store.Yes));
                d.Add(new TextField("f2", "d3 second field", Field.Store.Yes));
                d.Add(new StoredField("f3", new byte[] { 1, 2, 3, 4, 5 }));
                subwriter.AddDocument(d);
                subwriter.Dispose();
                SegmentInfos subsis = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(3, subsis.Count());
                FieldInfos subfis1 = IndexWriter.ReadFieldInfos(subsis.GetInfo(0));
                FieldInfos fis2 = IndexWriter.ReadFieldInfos(subsis.GetInfo(1));
                FieldInfos fis3 = IndexWriter.ReadFieldInfos(subsis.GetInfo(2));
                AssertEquals("f1", subfis1.GetFieldInfo(0).Name);
                AssertEquals("f2", subfis1.GetFieldInfo(1).Name);
                AssertEquals("f1", fis2.GetFieldInfo(0).Name);
                AssertNull(fis2.GetFieldInfo(1));
                AssertEquals("f3", fis2.GetFieldInfo(2).Name);
                AssertEquals("f1", fis3.GetFieldInfo(0).Name);
                AssertEquals("f2", fis3.GetFieldInfo(1).Name);
                AssertEquals("f3", fis3.GetFieldInfo(2).Name);
            }

            {
                IndexWriter subwriter = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
                subwriter.DeleteDocuments(new Term("f1", "d1"));
                // nuke the first segment entirely so that the segment with gaps is
                // loaded first!
                subwriter.ForceMergeDeletes();
                subwriter.Dispose();
            }

            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = new LogByteSizeMergePolicy();
            iwc.InfoStream = new FailOnNonBulkMergesInfoStream();
            IndexWriter writer = new IndexWriter(dir, iwc);
            writer.ForceMerge(1);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Count());
            FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.GetInfo(0));
            AssertEquals("f1", fis1.GetFieldInfo(0).Name);
            AssertEquals("f2", fis1.GetFieldInfo(1).Name);
            AssertEquals("f3", fis1.GetFieldInfo(2).Name);
            dir.Dispose();
        }
    }

    public virtual void TestManyFields()
    {
        int NUM_DOCS = AtLeast(200);
        int MAX_FIELDS = AtLeast(50);
        int[][] docs = new int[NUM_DOCS][];
        for (int i = 0; i < docs.Length; i++)
        {
            docs[i] = new int[4];
            for (int j = 0; j < docs[i].Length; j++)
            {
                docs[i][j] = Random().NextInt(MAX_FIELDS);
            }
        }

        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < NUM_DOCS; i++)
        {
            Document d = new Document();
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
                Field expected = GetField(int.Parse(fi.Name));
                AssertEquals(expected.FieldType.IndexOptions, fi.IndexOptions);
                AssertEquals(expected.FieldType.StoreTermVectors, fi.HasTermVectors);
            }
        }

        dir.Dispose();
    }

    private Field GetField(int number)
    {
        int mode = number % 16;
        string fieldName = "" + number;
        FieldType customType = new FieldType(TextField.TypeStored);
        FieldType customType2 = new FieldType(TextField.TypeStored);
        customType2.IsTokenized = false;
        FieldType customType3 = new FieldType(TextField.TypeNotStored);
        customType3.IsTokenized = false;
        FieldType customType4 = new FieldType(TextField.TypeNotStored);
        customType4.IsTokenized = false;
        customType4.StoreTermVectors = true;
        customType4.StoreTermVectorOffsets = true;
        FieldType customType5 = new FieldType(TextField.TypeNotStored);
        customType5.StoreTermVectors = true;
        customType5.StoreTermVectorOffsets = true;
        FieldType customType6 = new FieldType(TextField.TypeStored);
        customType6.IsTokenized = false;
        customType6.StoreTermVectors = true;
        customType6.StoreTermVectorOffsets = true;
        FieldType customType7 = new FieldType(TextField.TypeNotStored);
        customType7.IsTokenized = false;
        customType7.StoreTermVectors = true;
        customType7.StoreTermVectorOffsets = true;
        FieldType customType8 = new FieldType(TextField.TypeStored);
        customType8.IsTokenized = false;
        customType8.StoreTermVectors = true;
        customType8.StoreTermVectorPositions = true;
        FieldType customType9 = new FieldType(TextField.TypeNotStored);
        customType9.StoreTermVectors = true;
        customType9.StoreTermVectorPositions = true;
        FieldType customType10 = new FieldType(TextField.TypeStored);
        customType10.IsTokenized = false;
        customType10.StoreTermVectors = true;
        customType10.StoreTermVectorPositions = true;
        FieldType customType11 = new FieldType(TextField.TypeNotStored);
        customType11.IsTokenized = false;
        customType11.StoreTermVectors = true;
        customType11.StoreTermVectorPositions = true;
        FieldType customType12 = new FieldType(TextField.TypeStored);
        customType12.StoreTermVectors = true;
        customType12.StoreTermVectorOffsets = true;
        customType12.StoreTermVectorPositions = true;
        FieldType customType13 = new FieldType(TextField.TypeNotStored);
        customType13.StoreTermVectors = true;
        customType13.StoreTermVectorOffsets = true;
        customType13.StoreTermVectorPositions = true;
        FieldType customType14 = new FieldType(TextField.TypeStored);
        customType14.IsTokenized = false;
        customType14.StoreTermVectors = true;
        customType14.StoreTermVectorOffsets = true;
        customType14.StoreTermVectorPositions = true;
        FieldType customType15 = new FieldType(TextField.TypeNotStored);
        customType15.IsTokenized = false;
        customType15.StoreTermVectors = true;
        customType15.StoreTermVectorOffsets = true;
        customType15.StoreTermVectorPositions = true;
        switch (mode)
        {
            case 0:
                return new Field(fieldName, "some text", customType);
            case 1:
                return new TextField(fieldName, "some text", Field.Store.No);
            case 2:
                return new Field(fieldName, "some text", customType2);
            case 3:
                return new Field(fieldName, "some text", customType3);
            case 4:
                return new Field(fieldName, "some text", customType4);
            case 5:
                return new Field(fieldName, "some text", customType5);
            case 6:
                return new Field(fieldName, "some text", customType6);
            case 7:
                return new Field(fieldName, "some text", customType7);
            case 8:
                return new Field(fieldName, "some text", customType8);
            case 9:
                return new Field(fieldName, "some text", customType9);
            case 10:
                return new Field(fieldName, "some text", customType10);
            case 11:
                return new Field(fieldName, "some text", customType11);
            case 12:
                return new Field(fieldName, "some text", customType12);
            case 13:
                return new Field(fieldName, "some text", customType13);
            case 14:
                return new Field(fieldName, "some text", customType14);
            case 15:
                return new Field(fieldName, "some text", customType15);
            default:
                return null;
        }
    }
}

using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestFieldInfos : LuceneTestCase
{
    public virtual void DoTestFieldInfos()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document d1 = new Document();
        for (int subi = 0; subi < 15; subi++)
        {
            d1.Add(new StringField("f" + subi, "v" + subi, Field.Store.Yes));
        }

        writer.AddDocument(d1);
        writer.Commit();
        Document d2 = new Document();
        d2.Add(new StringField("f0", "v0", Field.Store.Yes));
        d2.Add(new StringField("f15", "v15", Field.Store.Yes));
        d2.Add(new StringField("f16", "v16", Field.Store.Yes));
        writer.AddDocument(d2);
        writer.Commit();
        Document d3 = new Document();
        writer.AddDocument(d3);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count());
        FieldInfos fis1 = IndexWriter.ReadFieldInfos(sis.GetInfo(0));
        FieldInfos fis2 = IndexWriter.ReadFieldInfos(sis.GetInfo(1));
        FieldInfos fis3 = IndexWriter.ReadFieldInfos(sis.GetInfo(2));
        // testing dense FieldInfos
        IEnumerator<FieldInfo> it = fis1.GetEnumerator();
        int i = 0;
        while (it.MoveNext())
        {
            FieldInfo fi = it.Current;
            AssertEquals(i, fi.Number);
            AssertEquals("f" + i, fi.Name);
            // lookup by number
            AssertEquals("f" + i, fis1.GetFieldInfo(i).Name);
            // lookup by name
            AssertEquals("f" + i, fis1.GetFieldInfo("f" + i).Name);
            i++;
        }

        // testing sparse FieldInfos
        // lookup by number
        AssertEquals("f0", fis2.GetFieldInfo(0).Name);
        // lookup by name
        AssertEquals("f0", fis2.GetFieldInfo("f0").Name);
        AssertNull(fis2.GetFieldInfo(1));
        AssertNull(fis2.GetFieldInfo("f1"));
        AssertEquals("f15", fis2.GetFieldInfo(15).Name);
        AssertEquals("f15", fis2.GetFieldInfo("f15").Name);
        AssertEquals("f16", fis2.GetFieldInfo(16).Name);
        AssertEquals("f16", fis2.GetFieldInfo("f16").Name);
        // testing empty FieldInfos
        // lookup by number
        AssertNull(fis3.GetFieldInfo(0));
        // lookup by name
        AssertNull(fis3.GetFieldInfo("f0"));
        AssertEquals(0, fis3.Count());
        IEnumerator<FieldInfo> it3 = fis3.GetEnumerator();
        AssertFalse(it3.MoveNext());
        dir.Dispose();
    }

    public virtual void TestFieldAttributes()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        FieldType type1 = new FieldType();
        type1.IsStored = true;
        type1.PutAttribute("testKey1", "testValue1");
        Document d1 = new Document();
        d1.Add(new Field("f1", "v1", type1));
        FieldType type2 = new FieldType(type1);
        // changing the value after copying shouldn't impact the original type1
        type2.PutAttribute("testKey1", "testValue2");
        writer.AddDocument(d1);
        writer.Commit();
        Document d2 = new Document();
        type1.PutAttribute("testKey1", "testValueX");
        type1.PutAttribute("testKey2", "testValue2");
        d2.Add(new Field("f1", "v2", type1));
        d2.Add(new Field("f2", "v2", type2));
        writer.AddDocument(d2);
        writer.Commit();
        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos fis = FieldInfos.GetMergedFieldInfos(reader);
        AssertEquals(fis.Count(), 2);
        IEnumerator<FieldInfo> it = fis.GetEnumerator();
        while (it.MoveNext())
        {
            FieldInfo fi = it.Current;
            switch (fi.Name)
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
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        Document d1 = new Document();
        FieldType type1 = new FieldType();
        type1.IsStored = true;
        type1.PutAttribute("att1", "attdoc1");
        d1.Add(new Field("f1", "v1", type1));
        // add field with the same name and an extra attribute
        type1.PutAttribute("att2", "attdoc1");
        d1.Add(new Field("f1", "v1", type1));
        writer.AddDocument(d1);
        Document d2 = new Document();
        type1.PutAttribute("att1", "attdoc2");
        type1.PutAttribute("att2", "attdoc2");
        type1.PutAttribute("att3", "attdoc2");
        FieldType type2 = new FieldType();
        type2.IsStored = true;
        type2.PutAttribute("att4", "attdoc2");
        d2.Add(new Field("f1", "v2", type1));
        d2.Add(new Field("f2", "v2", type2));
        writer.AddDocument(d2);
        writer.Commit();
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos fis = FieldInfos.GetMergedFieldInfos(reader);
        // test that attributes for f1 are introduced by d1,
        // and not modified by d2
        FieldInfo fi1 = fis.GetFieldInfo("f1");
        AssertEquals("attdoc1", fi1.GetAttribute("att1"));
        AssertEquals("attdoc1", fi1.GetAttribute("att2"));
        AssertNull(fi1.GetAttribute("att3"));
        // test that attributes for f2 are introduced by d2
        FieldInfo fi2 = fis.GetFieldInfo("f2");
        AssertEquals("attdoc2", fi2.GetAttribute("att4"));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergedFieldInfos_empty()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos actual = FieldInfos.GetMergedFieldInfos(reader);
        AssertSame(FieldInfos.Empty, actual);
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergedFieldInfos_singleLeaf()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d1 = new Document();
        d1.Add(new StringField("f1", "v1", Field.Store.Yes));
        writer.AddDocument(d1);
        writer.Commit();
        Document d2 = new Document();
        d2.Add(new StringField("f2", "v2", Field.Store.Yes));
        writer.AddDocument(d2);
        writer.Commit();
        writer.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(writer);
        FieldInfos actual = FieldInfos.GetMergedFieldInfos(reader);
        FieldInfos expected = reader.Leaves[0].Reader.FieldInfos;
        AssertEquals(1, reader.Leaves.Count);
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
            fieldNumbers.AddOrGet(new FieldInfo("field" + i, -1, false, false, false, IndexOptions.None, DocValuesType.None, DocValuesSkipIndexType.None, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, false, false));
        }

        int idx = fieldNumbers.AddOrGet(new FieldInfo("EleventhField", -1, false, false, false, IndexOptions.None, DocValuesType.None, DocValuesSkipIndexType.None, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, false, false));
        AssertEquals("Field numbers 0 through 9 were allocated", 10, idx);
        fieldNumbers.Clear();
        idx = fieldNumbers.AddOrGet(new FieldInfo("PostClearField", -1, false, false, false, IndexOptions.None, DocValuesType.None, DocValuesSkipIndexType.None, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, false, false));
        AssertEquals("Field numbers should reset after clear()", 0, idx);
    }
}

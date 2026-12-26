using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestOmitNorms : LuceneTestCase
{
    // Tests that merging of docs with different omitNorms throws error
    public virtual void TestMixedMergeThrowsError()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 3;
        iwc.MergePolicy = NewLogMergePolicy(2);
        IndexWriter writer = new IndexWriter(ram, iwc);
        Document d = new Document();
        // this field will have norms
        FieldType fieldType1 = new FieldType(TextField.TypeNotStored);
        fieldType1.OmitNorms = false;
        fieldType1.StoreTermVectors = false;
        Field f1 = new Field("f1", "This field has norms", fieldType1);
        d.Add(f1);
        // this field will NOT have norms
        FieldType fieldType2 = new FieldType(TextField.TypeNotStored);
        fieldType2.OmitNorms = true;
        fieldType2.StoreTermVectors = false;
        Field f2 = new Field("f2", "This field has NO norms in all docs", fieldType2);
        d.Add(f2);
        for (int i = 0; i < 30; i++)
        {
            writer.AddDocument(d);
        }

        // reverse omitNorms options for f1 and f2
        Document d2 = new Document();
        d2.Add(new Field("f1", "This field has NO norms", fieldType2));
        d2.Add(new Field("f2", "This field has norms", fieldType1));
        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.AddDocument(d2));
        AssertEquals("cannot change field \"f1\" from omitNorms=false to inconsistent omitNorms=true", exception.GetMessage());
        writer.ForceMerge(1);
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.FieldInfos;
        // assert original omitNorms
        AssertTrue("OmitNorms field bit must not be set.", fi.GetFieldInfo("f1").OmitsNorms == false);
        AssertTrue("OmitNorms field bit must be set.", fi.GetFieldInfo("f2").OmitsNorms);
        reader.Dispose();
        ram.Dispose();
    }

    // Make sure first adding docs that do not omitNorms for
    // field X, then adding docs that do omitNorms for that same
    // field,
    public virtual void TestMixedRAM()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy(2);
        IndexWriter writer = new IndexWriter(ram, iwc);
        Document d = new Document();
        // this field will have norms
        Field f1 = NewTextField("f1", "This field has norms", Field.Store.No);
        d.Add(f1);
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.OmitNorms = true;
        Field f2 = NewField("f2", "This field has NO norms in all docs", customType);
        d.Add(f2);
        for (int i = 0; i < 5; i++)
        {
            writer.AddDocument(d);
        }

        for (int i = 0; i < 20; i++)
        {
            writer.AddDocument(d);
        }

        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.FieldInfos;
        AssertTrue("OmitNorms field bit should not be set.", !fi.GetFieldInfo("f1").OmitsNorms);
        AssertTrue("OmitNorms field bit should be set.", fi.GetFieldInfo("f2").OmitsNorms);
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoNrm(Directory dir)
    {
        string[] files = dir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            // TODO: this relies upon filenames
            AssertFalse(files[i].EndsWith(".nrm") || files[i].EndsWith(".len"));
        }
    }

    // Verifies no *.nrm exists when all fields omit norms:
    public virtual void TestNoNrmFile()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 3;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(ram, iwc);
        LogMergePolicy lmp = (LogMergePolicy)writer.Config.MergePolicy;
        lmp.MergeFactor = 2;
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        Document d = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.OmitNorms = true;
        Field f1 = NewField("f1", "This field has no norms", customType);
        d.Add(f1);
        for (int i = 0; i < 30; i++)
        {
            writer.AddDocument(d);
        }

        writer.Commit();
        AssertNoNrm(ram);
        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        AssertNoNrm(ram);
        ram.Dispose();
    }
}

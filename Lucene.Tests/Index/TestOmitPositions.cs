using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestOmitPositions : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        Field f = NewField("foo", "this is a test test", ft);
        doc.Add(f);
        for (int i = 0; i < 100; i++)
        {
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        AssertNotNull(MultiTerms.GetTermPostingsEnum(reader, "foo", new BytesRef("test")));
        PostingsEnum de = TestUtil.Docs(Random(), reader, "foo", new BytesRef("test"), null, PostingsEnum.Freqs);
        while (de.NextDoc() != DocIdSetIterator.NoMoreDocs)
        {
            AssertEquals(2, de.Freq);
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Tests whether the DocumentWriter correctly enable the
    // omitTermFreqAndPositions bit in the FieldInfo
    public virtual void TestPositions()
    {
        Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter writer = new IndexWriter(ram, NewIndexWriterConfig(analyzer));
        Document d = new Document();
        // f1: docs only
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.IndexOptions = IndexOptions.Docs;
        Field f1 = NewField("f1", "This field has docs only", ft);
        d.Add(f1);
        FieldType ft2 = new FieldType(TextField.TypeNotStored);
        ft2.IndexOptions = IndexOptions.DocsAndFreqs;
        // f2: docs and freqs
        Field f2 = NewField("f2", "This field has docs and freqs", ft2);
        d.Add(f2);
        FieldType ft3 = new FieldType(TextField.TypeNotStored);
        ft3.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
        // f3: docs/freqs/positions
        Field f3 = NewField("f3", "This field has docs and freqs and positions", ft3);
        d.Add(f3);
        writer.AddDocument(d);
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.FieldInfos;
        // docs + docs = docs
        AssertEquals(IndexOptions.Docs, fi.GetFieldInfo("f1").IndexOptions);
        // docs/freqs + docs/freqs = docs/freqs
        AssertEquals(IndexOptions.DocsAndFreqs, fi.GetFieldInfo("f2").IndexOptions);
        // docs/freqs/pos + docs/freqs/pos = docs/freqs/pos
        AssertEquals(IndexOptions.DocsAndFreqsAndPositions, fi.GetFieldInfo("f3").IndexOptions);
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoPrx(Directory dir)
    {
        string[] files = dir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            AssertFalse(files[i].EndsWith(".prx"));
            AssertFalse(files[i].EndsWith(".pos"));
        }
    }

    // Verifies no *.prx exists when all fields omit term positions:
    public virtual void TestNoPrxFile()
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
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        Field f1 = NewField("f1", "This field has term freqs", ft);
        d.Add(f1);
        for (int i = 0; i < 30; i++)
            writer.AddDocument(d);
        writer.Commit();
        AssertNoPrx(ram);
        writer.Dispose();
        ram.Dispose();
    }
}

using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Index;
using Lucene.Util;
using static Lucene.Index.TermsEnum;

namespace Lucene.Codecs.Lucene90.Compressing;

public class TestCompressingTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        if (TestNightly)
        {
            return CompressingCodec.RandomInstance(Random());
        }
        else
        {
            return CompressingCodec.ReasonableInstance(Random());
        }
    }

    public virtual void TestDictionaryReuse()
    {
        FieldType type = new FieldType(TextField.TypeNotStored);
        type.StoreTermVectors = true;
        type.Freeze();
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.Codec = new LZ4WithPresetCompressingCodec(4096, 2, false, 8);
            iwc.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
            iwc.RAMBufferSizeMB = IndexWriterConfig.DefaultRamBufferSizeMb;
            iwc.MergePolicy = NoMergePolicy.Instance;
            using (IndexWriter writer = new IndexWriter(dir, iwc))
            {
                string[] values = new string[] { "a".Repeat(128), "b".Repeat(128), null, "c".Repeat(128), "d".Repeat(128), "e".Repeat(128) };
                foreach (string value in values)
                {
                    Document doc = new Document();
                    if (value != null)
                    {
                        doc.Add(new Field("text", value, type));
                    }

                    writer.AddDocument(doc);
                }

                using (DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(1, reader.Leaves.Count);
                    var vectors = reader.GetTermVectors();
                    // Docs 0 and 1 share one chunk; docs 2 (empty) and 3 share the next; docs 4 and 5 share
                    // the next.
                    foreach (int doc in new int[] { 0, 1, 2, 3, 4, 5, 3, 0, 2, 3 })
                    {
                        Terms terms = vectors.Get(doc, "text");
                        if (values[doc] == null)
                        {
                            AssertNull(terms);
                        }
                        else
                        {
                            AssertNotNull(terms);
                            TermsEnum iterator = terms.GetIterator();
                            AssertEquals(new BytesRef(values[doc]), iterator.Next());
                            AssertNull(iterator.Next());
                        }
                    }
                }
            }
        }
    }

    // https://issues.apache.org/jira/browse/LUCENE-5156
    public virtual void TestNoOrds()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.StoreTermVectors = true;
        doc.Add(new Field("foo", "this is a test", ft));
        iw.AddDocument(doc);
        LeafReader ir = GetOnlyLeafReader(iw.GetReader());
        Terms terms = ir.GetTermVectors().Get(0, "foo");
        AssertNotNull(terms);
        TermsEnum termsEnum = terms.GetIterator();
        AssertEquals(SeekStatus.Found, termsEnum.SeekCeil(new BytesRef("this")));
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => _ = termsEnum.Ord);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => termsEnum.SeekExact(0));
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// writes some tiny segments with incomplete compressed blocks, and ensures merge recompresses
    /// them.
    /// </summary>
    public virtual void TestChunkCleanup()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance);
        // we have to enforce certain things like maxDocsPerChunk to cause dirty chunks to be created
        // by this test.
        iwConf.Codec = CompressingCodec.RandomInstance(Random(), 4 * 1024, 4, false, 8);
        IndexWriter iw = new IndexWriter(dir, iwConf);
        DirectoryReader ir = DirectoryReader.Open(iw);
        for (int i = 0; i < 5; i++)
        {
            Document subdoc = new Document();
            FieldType subft = new FieldType(TextField.TypeNotStored);
            subft.StoreTermVectors = true;
            subdoc.Add(new Field("text", "not very long at all", subft));
            iw.AddDocument(subdoc);
            // force flush
            DirectoryReader subir2 = DirectoryReader.OpenIfChanged(ir);
            AssertNotNull(subir2);
            ir.Dispose();
            ir = subir2;
            // examine dirty counts:
            foreach (LeafReaderContext leaf in subir2.Leaves)
            {
                CodecReader subsr = (CodecReader)leaf.Reader;
                Lucene90CompressingTermVectorsReader subreader = (Lucene90CompressingTermVectorsReader)subsr.TermVectorsReader;
                AssertTrue(subreader.NumDirtyDocs > 0);
                AssertEquals(1, subreader.NumDirtyChunks);
            }
        }

        iw.Config.MergePolicy = NewLogMergePolicy();
        iw.ForceMerge(1);
        // add one more doc and merge again
        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.StoreTermVectors = true;
        doc.Add(new Field("text", "not very long at all", ft));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        DirectoryReader ir2 = DirectoryReader.OpenIfChanged(ir);
        AssertNotNull(ir2);
        ir.Dispose();
        ir = ir2;
        CodecReader sr = (CodecReader)GetOnlyLeafReader(ir);
        Lucene90CompressingTermVectorsReader reader = (Lucene90CompressingTermVectorsReader)sr.TermVectorsReader;
        // at most 2: the 5 chunks from 5 doc segment will be collapsed into a single chunk
        AssertTrue(reader.NumDirtyChunks <= 2);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}

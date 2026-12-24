using Lucene.Documents;
using Lucene.Tests.Util;

namespace Lucene.Index;

/// <summary>
/// Tests {@link org.apache.lucene.codecs.KnnVectorsReader#getVectorCount} on codec reader wrappers.
/// </summary>
public class TestGetVectorCountCodecWrappers : LuceneTestCase
{
    public virtual void TestSlowCompositeCodecReaderWrapperGetVectorCount()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 1, 0, 0, 0 }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.Commit();
                doc = new Lucene.Documents.Document();
                doc.Add(new KnnFloatVectorField("f", new float[] { 0, 1, 0, 0 }, VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(2, reader.Leaves().Count);
                IList<CodecReader> codecReaders = new List<CodecReader>(2);
                int expected = 0;
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    codecReaders.Add((CodecReader)ctx.Reader());
                    FloatVectorValues values = ctx.Reader().GetFloatVectorValues("f");
                    expected += values.Size();
                }

                CodecReader composite = SlowCompositeCodecReaderWrapper.Wrap(codecReaders);
                FieldInfo fieldInfo = composite.GetFieldInfos().FieldInfo("f");
                AssertEquals(expected, composite.GetVectorReader().GetVectorCount(fieldInfo));
            }
        }
    }
}

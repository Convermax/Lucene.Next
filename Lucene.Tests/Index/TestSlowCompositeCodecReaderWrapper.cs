using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestSlowCompositeCodecReaderWrapper : LuceneTestCase
{
    /// <summary>
    /// Copying merged vector values must work when some of the segments have no vectors.
    /// </summary>
    public virtual void TestCopyVectorValuesWithSegmentsMissingTheField()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = new IndexWriterConfig() { MergePolicy = NoMergePolicy.Instance };
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                w.AddDocument(VectorDoc(1));
                w.Commit();
                // a segment that has neither of the vector fields
                Document doc = new Document();
                doc.Add(new StringField("id", "no-vectors", Field.Store.No));
                w.AddDocument(doc);
                w.Commit();
                w.AddDocument(VectorDoc(2));
                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(3, reader.Leaves.Count);
                IList<CodecReader> codecReaders = new List<CodecReader>();
                foreach (LeafReaderContext ctx in reader.Leaves)
                {
                    codecReaders.Add((CodecReader)ctx.Reader);
                }

                CodecReader composite = SlowCompositeCodecReaderWrapper.Wrap(codecReaders);

                FloatVectorValues floats = composite.GetFloatVectorValues("float").Copy();
                AssertEquals(2, floats.Count);
                KnnVectorValues.DocIndexIterator it = floats.GetIterator();
                AssertEquals(0, it.NextDoc());
                AssertArrayEquals(new float[] { 1, 0, 0, 0 }, floats.GetVectorValue(it.Index), 0F);
                AssertEquals(2, it.NextDoc());
                AssertArrayEquals(new float[] { 2, 0, 0, 0 }, floats.GetVectorValue(it.Index), 0F);
                AssertEquals(DocIdSetIterator.NoMoreDocs, it.NextDoc());

                ByteVectorValues bytes = composite.GetByteVectorValues("byte").Copy();
                AssertEquals(2, bytes.Count);
                it = bytes.GetIterator();
                AssertEquals(0, it.NextDoc());
                AssertArrayEquals(new byte[] { 1, 0, 0, 0 }, bytes.GetVectorValue(it.Index));
                AssertEquals(2, it.NextDoc());
                AssertArrayEquals(new byte[] { 2, 0, 0, 0 }, bytes.GetVectorValue(it.Index));
                AssertEquals(DocIdSetIterator.NoMoreDocs, it.NextDoc());
            }
        }
    }

    private static Document VectorDoc(int value)
    {
        Document doc = new Document();
        doc.Add(new KnnFloatVectorField("float", new float[] { value, 0, 0, 0 }, VectorSimilarityFunction.Euclidean));
        doc.Add(new KnnByteVectorField("byte", new byte[] { (byte)value, 0, 0, 0 }, VectorSimilarityFunction.Euclidean));
        return doc;
    }
}

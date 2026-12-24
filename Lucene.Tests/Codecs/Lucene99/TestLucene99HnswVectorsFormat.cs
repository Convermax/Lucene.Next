using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.MatcherAssert.Matchers;
using static Lucene.Index.VectorSimilarityFunction;

namespace Lucene.Codecs.Lucene99;

public class TestLucene99HnswVectorsFormat : BaseKnnVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return TestUtil.GetDefaultCodec();
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene99HnswVectorsFormat(name=Lucene99HnswVectorsFormat, maxConn=10, beamWidth=20, tinySegmentsThreshold=100, flatVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer={0}()))";
        var defaultScorer = String.Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer");
        var memSegScorer = String.Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public AnonymousFilterCodec(string name, Codec @delegate) : base(name, @delegate)
        {
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene99HnswVectorsFormat(10, 20);
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(-1, 20)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(0, 20)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(20, 0)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(20, -1)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(512 + 1, 20)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(20, 3201)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene99HnswVectorsFormat(20, 100, 1, new SameThreadExecutorService())));
    }

    public virtual void TestSimpleOffHeapSize()
    {
        float[] vector = RandomVector(Random().NextInt(12, 500));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new KnnFloatVectorField("f", vector, DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    knnVectorsReader = knnVectorsReader.UnwrapReaderForField("f");
                    var fieldInfo = r.GetFieldInfos().FieldInfo("f");
                    var offHeap = knnVectorsReader.GetOffHeapByteSize(fieldInfo);
                    AssertEquals(vector.Length * sizeof(float), (long)(offHeap["vec"]));
                    AssertNotNull(offHeap["vex"]);
                    AssertEquals(2, offHeap.Count);
                }
            }
        }
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}

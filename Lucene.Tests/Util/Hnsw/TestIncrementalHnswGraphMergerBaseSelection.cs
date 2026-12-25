using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Tests which source graph {@link IncrementalHnswGraphMerger} picks as the base graph when some
/// candidates carry deletions.
/// </summary>
public class TestIncrementalHnswGraphMergerBaseSelection : LuceneTestCase
{
    private static readonly int Dim = 16;
    private static readonly int M = 16;
    private static readonly int BeamWidth = 100;
    private static readonly string VectorField = "v";
    private static readonly string IdField = "id";
    private static readonly int DeletePctThreshold = IncrementalHnswGraphMerger.DeletePctThreshold;

    // A deletes half of what the threshold allows, so it stays eligible as a base
    private static readonly int ADocs = 1000;
    private static readonly int ADeletes = ADocs * DeletePctThreshold / 200;
    // B has no deletions and falls strictly between A's live count and A's total node count
    private static readonly int BDocs = ADocs - ADeletes / 2;

    /// <summary>
    /// Segment A carries deletions under the threshold; segment B has none. B holds more live vectors
    /// than A but fewer nodes, so it must be chosen as the base regardless of the order in which the
    /// readers are added.
    /// </summary>
    public virtual void TestBaseGraphChosenByLiveCount()
    {
        AssertTrue(ADeletes > 0);
        AssertTrue(ADocs - ADeletes < BDocs && BDocs < ADocs);
        using (Directory dir = NewDirectory())
        {
            BuildIndex(dir, new int[] { ADocs, BDocs }, new int[] { ADeletes, 0 });
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IList<CodecReader> segments = Segments(reader);
                AssertEquals(2, segments.Count);
                CodecReader a = segments[0];
                CodecReader b = segments[1];
                AssertEquals(ADocs, a.MaxDoc());
                AssertEquals(ADocs - ADeletes, a.NumDocs());
                AssertEquals(BDocs, b.NumDocs());

                foreach (bool aFirst in new bool[] { true, false })
                {
                    foreach (bool concurrent in new bool[] { false, true })
                    {
                        IncrementalHnswGraphMerger merger = AddReaders(aFirst ? ListUtils.Of(a, b) : ListUtils.Of(b, a), concurrent);
                        AssertNotNull(merger.largestGraphReader);
                        AssertSame("aFirst=" + JavaText.Format(aFirst) + " concurrent=" + JavaText.Format(concurrent), b.GetVectorReader(), merger.largestGraphReader.reader);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Segments of random sizes and deletion counts, added in random order. The base must be a graph
    /// within the deletion threshold that has the most live vectors, or none if no graph is within the
    /// threshold.
    /// </summary>
    public virtual void TestBaseGraphHasMostLiveVectorsAmongEligible()
    {
        int numSegments = TestUtil.NextInt(Random(), 2, 6);
        int[] docs = new int[numSegments];
        int[] deletes = new int[numSegments];
        for (int s = 0; s < numSegments; s++)
        {
            docs[s] = TestUtil.NextInt(Random(), 10, 200);
            // half of the segments stay within the threshold; at least one doc stays live, otherwise the
            // segment is dropped
            int maxDeletes = Random().NextBoolean() ? docs[s] * DeletePctThreshold / 100 : docs[s] - 1;
            deletes[s] = TestUtil.NextInt(Random(), 0, maxDeletes);
        }

        using (Directory dir = NewDirectory())
        {
            BuildIndex(dir, docs, deletes);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IList<CodecReader> segments = new List<CodecReader>(Segments(reader));
                AssertEquals(numSegments, segments.Count);
                int expectedLive = -1;
                foreach (CodecReader segment in segments)
                {
                    int total = segment.MaxDoc();
                    int live = segment.NumDocs();
                    if ((total - live) * 100 / total <= DeletePctThreshold)
                    {
                        expectedLive = Math.Max(expectedLive, live);
                    }
                }

                for (int iter = 0; iter < 5; iter++)
                {
                    Collections.Shuffle(segments, Random());
                    foreach (bool concurrent in new bool[] { false, true })
                    {
                        IncrementalHnswGraphMerger merger = AddReaders(segments, concurrent);
                        if (expectedLive == -1)
                        {
                            AssertNull(merger.largestGraphReader);
                        }
                        else
                        {
                            AssertNotNull(merger.largestGraphReader);
                            CodecReader @base = Owner(segments, merger.largestGraphReader.reader);
                            AssertEquals("concurrent=" + JavaText.Format(concurrent), expectedLive, @base.NumDocs());
                        }
                    }
                }
            }
        }
    }

    private static IncrementalHnswGraphMerger AddReaders(IList<CodecReader> segments, bool concurrent)
    {
        FieldInfo fieldInfo = segments[0].GetFieldInfos().FieldInfo(VectorField);
        IncrementalHnswGraphMerger merger = concurrent ? new ConcurrentHnswMerger(fieldInfo, null, M, BeamWidth, null, 2) : new IncrementalHnswGraphMerger(fieldInfo, null, M, BeamWidth);
        foreach (CodecReader segment in segments)
        {
            merger.AddReader(segment.GetVectorReader(), doc => doc, segment.GetLiveDocs());
        }

        return merger;
    }

    private static CodecReader Owner(IList<CodecReader> segments, KnnVectorsReader vectorReader)
    {
        foreach (CodecReader segment in segments)
        {
            if (segment.GetVectorReader() == vectorReader)
            {
                return segment;
            }
        }

        throw new InvalidOperationException("base graph reader does not belong to any segment");
    }

    private static IList<CodecReader> Segments(DirectoryReader reader)
    {
        IList<CodecReader> segments = new List<CodecReader>();
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            segments.Add((CodecReader)ctx.Reader());
        }

        return segments;
    }

    /// <summary>
    /// Flushes one segment per entry of {@code docs}, then deletes the first docs of each segment.
    /// </summary>
    private void BuildIndex(Directory dir, int[] docs, int[] deletes)
    {
        IndexWriterConfig cfg = new IndexWriterConfig();
        cfg.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, BeamWidth, 0)));
        cfg.SetMergePolicy(NoMergePolicy.Instance);
        using (IndexWriter w = new IndexWriter(dir, cfg))
        {
            for (int s = 0; s < docs.Length; s++)
            {
                for (int i = 0; i < docs[s]; i++)
                {
                    Document doc = new Document();
                    doc.Add(new StringField(IdField, s + "_" + i, Field.Store.No));
                    float[] v = new float[Dim];
                    for (int j = 0; j < Dim; j++)
                    {
                        v[j] = Random().NextFloat();
                    }

                    doc.Add(new KnnFloatVectorField(VectorField, v));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            for (int s = 0; s < docs.Length; s++)
            {
                for (int i = 0; i < deletes[s]; i++)
                {
                    w.DeleteDocuments(new Term(IdField, s + "_" + i));
                }
            }

            w.Commit();
        }
    }
}

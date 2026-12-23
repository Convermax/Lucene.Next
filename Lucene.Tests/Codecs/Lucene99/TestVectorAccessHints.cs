using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Store;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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
using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;

namespace Lucene.Codecs.Lucene99;
/// <summary>
/// Who says how vector files are read: the format that walks them, rather than the one that holds
/// them. Directories decide what to make of it.
/// </summary>
public class TestVectorAccessHints : LuceneTestCase
{
    private static readonly int DIM = 8;
    private static readonly string FIELD = "field";

    /// <summary>
    /// The vectors the graph build scores against, reopened from the segment the merge just wrote.
    /// </summary>
    public virtual void TestMergedVectorsStateTheirAccessPattern()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            // threshold 0: always build the graph, whatever the segment size
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene99HnswVectorsFormat(Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 0))))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    AddDocuments(w, 128);
                    w.Commit();
                }

                opens.Clear();
                w.ForceMerge(1);
            }

            AssertVectorHints(opens.EndingWith(Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION), opens);
        }
    }

    /// <summary>
    /// The quantized vectors a merge writes to a temporary file and scores against.
    /// </summary>
    public virtual void TestMergeTemporaryFileStatesItsAccessPattern()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            // an asymmetric encoding quantizes the query side differently, which is what makes the merge
            // write these query vectors to a temporary file
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE, Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN, Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH, 1, null, 0))))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    AddDocuments(w, 128);
                    w.Commit();
                }

                opens.Clear();
                w.ForceMerge(1);
            }

            IList<Open> temps = new List<Open>();
            foreach (Open open in opens.EndingWith("tmp"))
            {
                if (open.name.Contains("_queries_"))
                {
                    temps.Add(open);
                }
            }

            MatcherAssert.AssertThat("no temporary file was read back: " + opens, temps, Not(Empty()));
            AssertVectorHints(temps, opens);
        }
    }

    /// <summary>
    /// A flat format on its own says nothing about how its vectors are read. Only a format that walks
    /// them, like HNSW, knows that, so only it asks for random access.
    /// </summary>
    public virtual void TestFlatFormatClaimsNoAccessPattern()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene99HnswVectorsFormat())))
            {
                AddDocuments(w, 16);
                w.Commit();
            }

            opens.Clear();
            new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer()).FieldsReader(FlatReadState(dir, IOContext.DEFAULT)).Dispose();

            foreach (Open open in VectorFileOpens(opens))
            {
                AssertNull("a flat format assumed how its vectors are read: " + open, open.Hint());
            }
        }
    }

    /// <summary>
    /// A caller that says how it reads the vectors is followed, whatever the format would say.
    /// </summary>
    public virtual void TestReadStateAccessHintWins()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene99HnswVectorsFormat())))
            {
                AddDocuments(w, 16);
                w.Commit();
            }

            opens.Clear();
            new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer()).FieldsReader(FlatReadState(dir, IOContext.DEFAULT.WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.SEQUENTIAL))).Dispose();

            foreach (Open open in VectorFileOpens(opens))
            {
                AssertEquals("the format ignored what the caller asked for: " + open, DataAccessHint.SEQUENTIAL, open.Hint());
            }
        }
    }

    /// <summary>
    /// A graph scores the quantized vectors as it walks and reads the raw ones back to rescore. Both
    /// are read at random, and both take the access pattern asked of the format holding them.
    /// </summary>
    public virtual void TestQuantizedAndRawVectorsAreReadAtRandom()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene104HnswScalarQuantizedVectorsFormat())))
            {
                opens.Clear();
                AddDocuments(w, 16);
                w.Commit();
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    AssertEquals(1, reader.Leaves().Count);
                }
            }

            IList<Open> quantized = opens.EndingWith("veq");
            MatcherAssert.AssertThat("no quantized vectors were opened: " + opens, quantized, Not(Empty()));
            foreach (Open open in quantized)
            {
                if (open.context.Hints().Contains(ReadOnceHint.INSTANCE) == false)
                {
                    AssertEquals("the quantized vectors are scored in graph order: " + open, DataAccessHint.RANDOM, open.Hint());
                }
            }

            foreach (Open open in VectorFileOpens(opens))
            {
                AssertEquals("the raw vectors are rescored at random: " + open, DataAccessHint.RANDOM, open.Hint());
            }
        }
    }

    /// <summary>
    /// What a writer says about the vector files it creates.
    /// </summary>
    public virtual void TestWrittenVectorsSayWhatTheyHold()
    {
        Opens creates = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), new Opens(), creates))
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene99HnswVectorsFormat())))
            {
                AddDocuments(w, 16);
            }

            foreach (string extension in ListUtils.Of(Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION, Lucene99HnswVectorsFormat.VECTOR_INDEX_EXTENSION))
            {
                IList<Open> written = creates.EndingWith(extension);
                MatcherAssert.AssertThat("nothing was created: " + creates, written, Not(Empty()));
                foreach (Open create in written)
                {
                    MatcherAssert.AssertThat("created without saying it holds vectors: " + create, create.context.Hints(), HasItem(FileDataHint.KNN_VECTORS));
                    MatcherAssert.AssertThat("the vectors a graph searches are worth keeping: " + create, create.context.Hints(), Not(HasItem(NoReuseHint.INSTANCE)));
                }
            }
        }
    }

    /// <summary>
    /// The raw vectors a quantized format keeps only to rescore, as they are written.
    /// </summary>
    public virtual void TestWrittenRescoreVectorsSayTheyAreNotReused()
    {
        Opens creates = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), new Opens(), creates))
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, WriterConfig(new Lucene104HnswScalarQuantizedVectorsFormat())))
            {
                AddDocuments(w, 16);
            }

            IList<Open> raw = creates.EndingWith(Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION);
            MatcherAssert.AssertThat("no raw vectors were created: " + creates, raw, Not(Empty()));
            foreach (Open create in raw)
            {
                MatcherAssert.AssertThat("the raw vectors are only read back to rescore: " + create, create.context.Hints(), HasItem(NoReuseHint.INSTANCE));
            }

            IList<Open> quantized = creates.EndingWith("veq");
            MatcherAssert.AssertThat("no quantized vectors created: " + creates, quantized, Not(Empty()));
            foreach (Open create in quantized)
            {
                MatcherAssert.AssertThat("the quantized vectors a graph searches are worth keeping: " + create, create.context.Hints(), Not(HasItem(NoReuseHint.INSTANCE)));
            }
        }
    }

    /// <summary>
    /// A read state for the flat format holding the vectors of the single segment in {@code dir}.
    /// </summary>
    private static SegmentReadState FlatReadState(Lucene.Store.Directory dir, IOContext context)
    {
        Lucene.Index.SegmentInfo info = SegmentInfos.ReadLatestCommit(dir).Info(0).info;
        FieldInfos fieldInfos = info.GetCodec().FieldInfosFormat().Read(dir, info, "", IOContext.DEFAULT);
        return new SegmentReadState(dir, info, fieldInfos, context, "Lucene99HnswVectorsFormat_0");
    }

    /// <summary>
    /// Opens of the vectors data file, skipping the ones integrity checks make.
    /// </summary>
    private static IList<Open> VectorFileOpens(Opens opens)
    {
        IList<Open> vectorOpens = opens.EndingWith(Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION).Stream().Filter(open => open.context.Hints().Contains(ReadOnceHint.INSTANCE) == false).ToList();
        MatcherAssert.AssertThat("no vectors were opened: " + opens, vectorOpens, Not(Empty()));
        return vectorOpens;
    }

    private static void AssertVectorHints(IList<Open> allOpens, Opens opens)
    {
        IList<Open> vectorOpens = new List<Open>();
        foreach (Open open in allOpens)
        {
            // integrity checks read the file once, front to back, and say so with READONCE
            if (open.context.Hints().Contains(ReadOnceHint.INSTANCE) == false)
            {
                vectorOpens.Add(open);
            }
        }

        MatcherAssert.AssertThat("no vectors were opened: " + opens, vectorOpens, Not(Empty()));
        foreach (Open open in vectorOpens)
        {
            MatcherAssert.AssertThat("opened without saying it holds vectors: " + open, open.context.Hints(), HasItem(FileDataHint.KNN_VECTORS));
            MatcherAssert.AssertThat("opened without saying how it is read: " + open, open.context.Hints(), HasItem(DataAccessHint.RANDOM));
        }
    }

    private static Lucene.Index.IndexWriterConfig WriterConfig(KnnVectorsFormat format)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
        // keep the vector files out of a compound file so the directory sees them by name
        iwc.SetUseCompoundFile(false);
        return iwc;
    }

    private static void AddDocuments(Lucene.Index.IndexWriter w, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField(FIELD, BaseKnnVectorsFormatTestCase.RandomNormalizedVector(DIM), VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
        }
    }

    /// <summary>
    /// One {@link Directory#openInput} or {@link Directory#createOutput} call.
    /// </summary>
    private record Open(string name, IOContext context)
    {
        internal virtual DataAccessHint? Hint()
        {
            return context.Hints().OfType<DataAccessHint>().Select(hint => (DataAccessHint?)hint).FirstOrDefault();
        }

        public override string ToString()
        {
            return name + " " + context.Hints();
        }
    }

    private sealed class Opens
    {
        private readonly IList<Open> opens = new List<Open>();

        internal void Record(string name, IOContext context)
        {
            lock (this)
            {
                opens.Add(new Open(name, context));
            }
        }

        internal void Clear()
        {
            lock (this)
            {
                opens.Clear();
            }
        }

        internal IList<Open> EndingWith(string extension)
        {
            lock (this)
            {
                IList<Open> matching = new List<Open>();
                foreach (Open open in opens)
                {
                    if (open.name.EndsWith("." + extension))
                    {
                        matching.Add(open);
                    }
                }

                return matching;
            }
        }

        public override string ToString()
        {
            lock (this)
            {
                return opens.ToString();
            }
        }
    }

    private sealed class RecordingDirectory : FilterDirectory
    {
        private readonly Opens opens;
        private readonly Opens creates;

        internal RecordingDirectory(Lucene.Store.Directory @in, Opens opens) : this(@in, opens, new Opens())
        {
        }

        internal RecordingDirectory(Lucene.Store.Directory @in, Opens opens, Opens creates) : base(@in)
        {
            this.opens = opens;
            this.creates = creates;
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            opens.Record(name, context);
            return base.OpenInput(name, context);
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, IOContext context)
        {
            creates.Record(name, context);
            return base.CreateOutput(name, context);
        }
    }
}

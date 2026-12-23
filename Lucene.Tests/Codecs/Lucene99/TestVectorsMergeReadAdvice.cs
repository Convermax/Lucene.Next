using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Document;
using Lucene.Store;
using Lucene.Codecs.Lucene104;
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

namespace Lucene.Codecs.Lucene99;
/// <summary>
/// A merge reads the raw vectors front to back while a graph search reads them at random, and read
/// advice applies to a whole mapping, so a merge opens the data file for itself.
/// </summary>
public class TestVectorsMergeReadAdvice : LuceneTestCase
{
    private static readonly int DIM = 8;

    public virtual void TestMergeOpensItsOwnVectors()
    {
        AssertMergeOpensItsOwnVectors(new Lucene99HnswVectorsFormat(), false);
    }

    public virtual void TestQuantizedMergeOpensItsOwnVectors()
    {
        AssertMergeOpensItsOwnVectors(new Lucene104HnswScalarQuantizedVectorsFormat(), true);
    }

    /// <param name = "noReuse">whether the format opens its raw vectors with {@link NoReuseHint}</param>
    private static void AssertMergeOpensItsOwnVectors(KnnVectorsFormat format, bool noReuse)
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            iwc.SetUseCompoundFile(false); // so the directory sees the data file by name
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    for (int i = 0; i < 64; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        w.AddDocument(doc);
                    }

                    w.Commit();
                }

                // searches open the segments first, so the merge finds readers that are already open
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    AssertEquals(2, reader.Leaves().Count);
                    opens.Clear();
                    w.ForceMerge(1);

                    // the merge is over, so what it opened is gone even though the segments are still open
                    IList<Open> sequential = SequentialOpens(opens);
                    AssertFalse("the merge never opened the vectors for itself: " + opens, sequential.IsEmpty());
                    foreach (Open open in sequential)
                    {
                        AssertTrue("the merge did not read the vectors it opened: " + open, open.Read());
                        AssertTrue("the merge kept its vectors open: " + open, open.Closed());
                        AssertEquals("the merge mapping keeps what the format said: " + open, noReuse, open.Hints().Contains(NoReuseHint.INSTANCE));
                    }
                }
            }

            AssertEquals("the merge re-advised the vectors searches are reading: " + opens, ListUtils.Of<string>(), opens.Advised());
        }
    }

    /// <summary>
    /// In a compound segment, a merge reads the vectors through a mapping of the compound file of its
    /// own, opened without advice and closed with the segment's reader.
    /// </summary>
    public virtual void TestACompoundMergeOpensItsOwnMapping()
    {
        KnnVectorsFormat format = Random().NextBoolean() ? new Lucene99HnswVectorsFormat() : new Lucene104HnswScalarQuantizedVectorsFormat();
        Opens opens = new Opens();
        IList<Open> mergeOpens;
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            iwc.SetUseCompoundFile(true);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    for (int i = 0; i < 64; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        w.AddDocument(doc);
                    }

                    w.Commit();
                }

                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    IList<string> compoundFiles = new List<string>();
                    foreach (var leaf in reader.Leaves())
                    {
                        SegmentReader segmentReader = (SegmentReader)leaf.Reader();
                        AssertTrue(segmentReader.GetSegmentInfo().info.GetUseCompoundFile());
                        compoundFiles.Add(segmentReader.GetSegmentName() + ".cfs");
                    }

                    compoundFiles.Sort(null);
                    opens.Clear();
                    w.ForceMerge(1);

                    // the segments were open before the merge, so opening their compound files again is the
                    // merge
                    mergeOpens = opens.All().Stream().Filter(o => compoundFiles.Contains(o.Name())).ToList();
                    AssertEquals("the merge mapped each compound file once: " + opens, compoundFiles, mergeOpens.Stream().Map(x => x.Name()).Sorted().ToList());
                    foreach (Open open in mergeOpens)
                    {
                        AssertTrue("the merge did not read its mapping: " + open, open.Read());
                        AssertEquals("opened without advice: " + open, Set.Of<object>(), open.Hints());
                    }
                }
            }
        }

        foreach (Open open in mergeOpens)
        {
            AssertTrue("closed with the segment's reader: " + open, open.Closed());
        }
    }

    /// <summary>
    /// A reader a merge opened already reads the vectors the way a merge does.
    /// </summary>
    public virtual void TestAMergeReadsThroughTheReaderItOpened()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        w.AddDocument(doc);
                    }

                    w.Commit();
                }
                // no reader is open, so the merge opens the segments itself, with a merge context
                opens.Clear();
                w.ForceMerge(1);
            }

            AssertEquals("the merge mapped vectors its own readers already map: " + opens, ListUtils.Of(), SequentialOpens(opens));
            AssertEquals("the merge re-advised the vectors: " + opens, ListUtils.Of(), opens.Advised());
        }
    }

    /// <summary>
    /// Searches that do not read the vectors at random leave nothing for a merge to undo.
    /// </summary>
    public virtual void TestNoMappingWhenSearchesDoNotReadAtRandom()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                SegmentReader segment = (SegmentReader)GetOnlyLeafReader(reader);
                using (FlatVectorsReader flat = FlatReader(dir, segment, IOContext.DEFAULT))
                {
                    opens.Clear();
                    AssertSame(flat, flat.GetMergeInstance());
                    flat.FinishMerge();
                    AssertEquals("nothing to map again: " + opens, ListUtils.Of(), opens.All());
                }
            }
        }
    }

    /// <summary>
    /// The merge mapping changes how the file is read and keeps everything else the caller said.
    /// </summary>
    public virtual void TestTheMergeMappingKeepsWhatTheCallerSaid()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                SegmentReader segment = (SegmentReader)GetOnlyLeafReader(reader);
                IOContext searchContext = IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM, NoReuseHint.INSTANCE, CallerHint.INSTANCE);
                using (FlatVectorsReader flat = FlatReader(dir, segment, searchContext))
                {
                    opens.Clear();
                    FlatVectorsReader mergeInstance = flat.GetMergeInstance();
                    IList<Open> mapped = SequentialOpens(opens);
                    AssertEquals("one mapping for the merge: " + opens, 1, mapped.Count);
                    ISet<object> hints = mapped[0].Hints();
                    AssertTrue("the caller's hint is kept: " + hints, hints.Contains(CallerHint.INSTANCE));
                    AssertTrue(hints.Contains(NoReuseHint.INSTANCE));
                    AssertTrue(hints.Contains(FileTypeHint.DATA));
                    AssertTrue(hints.Contains(FileDataHint.KNN_VECTORS));
                    AssertFalse("searches read at random, not the merge: " + hints, hints.Contains(DataAccessHint.RANDOM));
                    mergeInstance.FinishMerge();
                }
            }
        }
    }

    /// <summary>
    /// A hint only the caller knows about.
    /// </summary>
    private enum CallerHint
    {
        INSTANCE
    }

    /// <summary>
    /// A flat vectors reader over the only vectors file of {@code segment}, opened with {@code
    /// context}.
    /// </summary>
    private static FlatVectorsReader FlatReader(Lucene.Store.Directory dir, SegmentReader segment, IOContext context)
    {
        string vectorData = null;
        foreach (string file in segment.GetSegmentInfo().Files())
        {
            if (file.EndsWith("." + Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION))
            {
                vectorData = file;
            }
        }

        AssertNotNull(vectorData);
        string segmentName = segment.GetSegmentInfo().info.name;
        // the per-field suffix, between the segment name and the extension
        string suffix = vectorData.SubstringFromTo(segmentName.Length + 1, vectorData.LastIndexOf('.'));
        SegmentReadState state = new SegmentReadState(dir, segment.GetSegmentInfo().info, segment.GetFieldInfos(), context, suffix);
        return new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer()).FieldsReader(state);
    }

    public virtual void TestTheMappingIsSharedThenReleasedByTheLastMergeInstance()
    {
        AssertMappingIsSharedThenReleasedByTheLastMergeInstance(new Lucene99HnswVectorsFormat());
    }

    public virtual void TestQuantizedMappingIsSharedThenReleasedByTheLastMergeInstance()
    {
        AssertMappingIsSharedThenReleasedByTheLastMergeInstance(new Lucene104HnswScalarQuantizedVectorsFormat());
    }

    private static void AssertMappingIsSharedThenReleasedByTheLastMergeInstance(KnnVectorsFormat format)
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("field");
                opens.Clear();

                KnnVectorsReader first = vectors.GetMergeInstance();
                IList<Open> mapped = SequentialOpens(opens);
                AssertEquals("one mapping for the first merge instance: " + opens, 1, mapped.Count);

                KnnVectorsReader second = vectors.GetMergeInstance();
                AssertEquals("a second merge instance shares it: " + opens, 1, SequentialOpens(opens).Count);

                first.FinishMerge();
                AssertFalse("still held by the second instance: " + opens, mapped[0].Closed());

                second.FinishMerge();
                AssertTrue("released by the last instance: " + opens, mapped[0].Closed());

                KnnVectorsReader third = vectors.GetMergeInstance();
                AssertEquals("a later merge maps it again: " + opens, 2, SequentialOpens(opens).Count);
                third.FinishMerge();
            }
        }
    }

    /// <summary>
    /// Fields sharing a reader each ask it for a merge instance, so one segment has several merge
    /// instances at once. They share one mapping, each through a clone of its own.
    /// </summary>
    public virtual void TestFieldsSharingAReaderShareOneMapping()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            int segments = 3;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new KnnFloatVectorField("a", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        doc.Add(new KnnFloatVectorField("b", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        doc.Add(new KnnFloatVectorField("c", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                        w.AddDocument(doc);
                    }

                    w.Commit();
                }

                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    AssertEquals(segments, reader.Leaves().Count);
                    opens.Clear();
                    w.ForceMerge(1);

                    IList<Open> sequential = SequentialOpens(opens);
                    AssertEquals("one mapping per merged segment: " + opens, segments, sequential.Count);
                    foreach (Open open in sequential)
                    {
                        AssertTrue("released once every field was done: " + open, open.Closed());
                    }
                }
            }
        }
    }

    /// <summary>
    /// A merge instance gives the mapping back once. Finishing it again, or finishing the reader it
    /// came from, must not release the mapping another merge instance still reads.
    /// </summary>
    public virtual void TestOnlyAMergeInstanceReleasesTheMappingAndOnlyOnce()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            IList<Open> mapped;
            KnnVectorsReader third;
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("field");
                opens.Clear();

                KnnVectorsReader first = vectors.GetMergeInstance();
                KnnVectorsReader second = vectors.GetMergeInstance();
                mapped = SequentialOpens(opens);
                AssertEquals("one mapping for both merge instances: " + opens, 1, mapped.Count);

                first.FinishMerge();
                first.FinishMerge();
                AssertFalse("finishing twice released another's hold: " + opens, mapped[0].Closed());

                vectors.FinishMerge();
                AssertFalse("the reader itself holds nothing to release: " + opens, mapped[0].Closed());

                // the second instance still reads through the mapping
                FloatVectorValues values = second.GetFloatVectorValues("field");
                AssertEquals(DIM, values.VectorValue(0).Length);

                second.FinishMerge();
                AssertTrue("released by the last instance: " + opens, mapped[0].Closed());

                // a merge instance left unfinished when the reader closes
                third = vectors.GetMergeInstance();
                mapped = SequentialOpens(opens);
                AssertEquals(2, mapped.Count);
            }

            AssertTrue("closed with the reader: " + opens, mapped[1].Closed());
            // and finishing it afterwards does not close it a second time
            third.FinishMerge();
        }
    }

    /// <summary>
    /// The mapping goes with the reader, even if no merge ever says it is finished.
    /// </summary>
    public virtual void TestTheMappingIsClosedWithTheReader()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            IList<Open> mapped;
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("field");
                opens.Clear();

                // a merge instance nobody finishes, as an abandoned merge leaves behind
                AssertNotNull(vectors.GetMergeInstance());
                mapped = SequentialOpens(opens);
                AssertEquals("one mapping for the merge instance: " + opens, 1, mapped.Count);
                AssertFalse("still held by the merge instance: " + opens, mapped[0].Closed());
            }

            AssertTrue("closed with the reader: " + mapped[0], mapped[0].Closed());
        }
    }

    /// <summary>
    /// A merge open that fails leaves nothing behind, so a later merge still releases the mapping.
    /// </summary>
    public virtual void TestAFailedMergeOpenIsNotCountedAsAMergeInstance()
    {
        Opens opens = new Opens();
        AtomicBoolean failMergeOpens = new AtomicBoolean();
        using (Lucene.Store.Directory dir = new AnonymousRecordingDirectory(failMergeOpens, opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat()));
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 16; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                    w.AddDocument(doc);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("field");
                opens.Clear();

                failMergeOpens.Set(true);
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => vectors.GetMergeInstance());
                AssertEquals("a failed open maps nothing: " + opens, ListUtils.Of<Open>(), SequentialOpens(opens));

                failMergeOpens.Set(false);
                KnnVectorsReader merging = vectors.GetMergeInstance();
                IList<Open> mapped = SequentialOpens(opens);
                AssertEquals("one mapping for the one merge instance: " + opens, 1, mapped.Count);

                merging.FinishMerge();
                AssertTrue("released by the only merge instance: " + opens, mapped[0].Closed());
            }
        }
    }

    private sealed class AnonymousRecordingDirectory(AtomicBoolean failMergeOpens, Opens opens) : RecordingDirectory(NewDirectory(), opens)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (failMergeOpens.Get() && name.EndsWith(".vec") && context.DoContext() == IOContext.Context.MERGE)
            {
                throw new System.IO.IOException("injected");
            }

            return base.OpenInput(name, context);
        }
    }

    private static float[] Vector()
    {
        float[] v = new float[DIM];
        for (int i = 0; i < DIM; i++)
        {
            v[i] = Random().NextFloat() + 0.01F;
        }

        return v;
    }

    /// <summary>
    /// The opens a merge made for itself: the vector data, read front to back.
    /// </summary>
    private static IList<Open> SequentialOpens(Opens opens)
    {
        IList<Open> sequential = new List<Open>();
        foreach (Open open in opens.All())
        {
            // integrity checks read a file once, front to back, and say so with READONCE
            if (open.Name().EndsWith(".vec") && open.Hint() == DataAccessHint.SEQUENTIAL && open.Hints().Contains(ReadOnceHint.INSTANCE) == false)
            {
                AssertEquals("the open says a merge is reading, so a directory can route it: " + open, IOContext.Context.MERGE, open.Context());
                sequential.Add(open);
            }
        }

        return sequential;
    }

    /// <summary>
    /// One {@link Directory#openInput} call.
    /// </summary>
    private sealed class Open
    {
        private readonly string name;
        private readonly IOContext context;
        internal volatile bool closed;
        internal volatile bool read;

        internal Open(string name, IOContext context)
        {
            this.name = name;
            this.context = context;
        }

        internal string Name()
        {
            return name;
        }

        internal ISet<object> Hints()
        {
            return context.Hints();
        }

        internal DataAccessHint? Hint()
        {
            return context.Hints().OfType<DataAccessHint>().Select(hint => (DataAccessHint?)hint).FirstOrDefault();
        }

        internal IOContext.Context Context()
        {
            return context.DoContext();
        }

        internal bool Closed()
        {
            return closed;
        }

        /// <summary>
        /// Whether the input was sliced, which is how the vectors are read.
        /// </summary>
        internal bool Read()
        {
            return read;
        }

        public override string ToString()
        {
            return name + " [hint=" + Hint() + " closed=" + JavaText.Format(closed) + " read=" + JavaText.Format(read) + "]";
        }
    }

    private sealed class Opens
    {
        private readonly IList<Open> opens = new List<Open>();
        private readonly IList<string> advised = new List<string>();

        internal Open Record(string name, IOContext context)
        {
            lock (this)
            {
                Open open = new Open(name, context);
                opens.Add(open);
                return open;
            }
        }

        /// <summary>
        /// Files whose advice was changed after they were opened.
        /// </summary>
        internal void RecordAdvice(string name)
        {
            lock (this)
            {
                advised.Add(name);
            }
        }

        internal IList<Open> All()
        {
            lock (this)
            {
                return ListUtils.CopyOf(opens);
            }
        }

        internal IList<string> Advised()
        {
            lock (this)
            {
                return ListUtils.CopyOf(advised);
            }
        }

        internal void Clear()
        {
            lock (this)
            {
                opens.Clear();
                advised.Clear();
            }
        }

        public override string ToString()
        {
            lock (this)
            {
                return "opens: " + opens + ", advised: " + advised;
            }
        }
    }

    private class RecordingDirectory : FilterDirectory
    {
        private readonly Opens opens;

        internal RecordingDirectory(Lucene.Store.Directory @in, Opens opens) : base(@in)
        {
            this.opens = opens;
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            Open open = opens.Record(name, context);
            return new RecordingIndexInput(base.OpenInput(name, context), name, open, opens);
        }
    }

    private sealed class RecordingIndexInput : FilterIndexInput
    {
        private readonly string name;
        private readonly Open open;
        private readonly Opens opens;

        internal RecordingIndexInput(IndexInput @in, string name, Open open, Opens opens) : base("Recording(" + name + ")", @in)
        {
            this.name = name;
            this.open = open;
            this.opens = opens;
        }

        public override void UpdateIOContext(IOContext context)
        {
            opens.RecordAdvice(name);
            @in.UpdateIOContext(context);
        }

        public override void Dispose()
        {
            open.closed = true;
            @in.Dispose();
        }

        public override IndexInput Clone()
        {
            return new RecordingIndexInput(@in.Clone(), name, open, opens);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            open.read = true;
            return new RecordingIndexInput(@in.Slice(sliceDescription, offset, length), name, open, opens);
        }
    }
}

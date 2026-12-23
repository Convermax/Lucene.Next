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
/// Raw vectors read at random get a second input for sequential reads, shared by merges and
/// sequential values and closed with the reader.
/// </summary>
public class TestVectorsMergeReadAdvice : LuceneTestCase
{
    private static readonly int DIM = 8;

    private static IList<KnnVectorsFormat> Formats()
    {
        return ListUtils.Of<KnnVectorsFormat>(new Lucene99HnswVectorsFormat(), new Lucene104HnswScalarQuantizedVectorsFormat());
    }

    public virtual void TestMergeOpensTheVectorsAgain()
    {
        foreach (KnnVectorsFormat format in Formats())
        {
            IList<Open> opens = new CopyOnWriteArrayList<Open>();
            IList<Open> sequential;
            using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
            using (Lucene.Index.IndexWriter w = Writer(dir, format, false))
            {
                AddSegments(w, 2);

                // open the segments first, so the merge reuses readers that read at random
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    AssertEquals(2, reader.Leaves().Count);
                    opens.Clear();
                    w.ForceMerge(1);

                    sequential = SequentialOpens(opens);
                    AssertEquals(opens.ToString(), 2, sequential.Count);
                    foreach (Open open in sequential)
                    {
                        AssertTrue(open.ToString(), open.read);
                        AssertEquals("keeps the format's hints: " + open, format is Lucene104HnswScalarQuantizedVectorsFormat, open.context.Hints().Contains(NoReuseHint.INSTANCE));
                    }
                }
            }

            foreach (Open open in sequential)
            {
                AssertTrue("closed with the reader: " + open, open.closed);
            }
        }
    }

    /// <summary>
    /// In a compound segment, a merge opens the compound file again, without advice.
    /// </summary>
    public virtual void TestCompoundMergeOpensTheCompoundFileAgain()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        IList<Open> cfsOpens;
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        using (Lucene.Index.IndexWriter w = Writer(dir, new Lucene99HnswVectorsFormat(), true))
        {
            AddSegments(w, 2);
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(2, reader.Leaves().Count);
                opens.Clear();
                w.ForceMerge(1);
                cfsOpens = opens.Stream().Filter(o => o.name.EndsWith(".cfs")).ToList();
                AssertEquals(opens.ToString(), 2, cfsOpens.Count);
                foreach (Open open in cfsOpens)
                {
                    AssertTrue(open.ToString(), open.read);
                    AssertEquals(open.ToString(), Set.Of<object>(), open.context.Hints());
                }
            }
        }

        foreach (Open open in cfsOpens)
        {
            AssertTrue("closed with the reader: " + open, open.closed);
        }
    }

    /// <summary>
    /// A reader opened by a merge already reads sequentially.
    /// </summary>
    public virtual void TestMergeReadsThroughTheReaderItOpened()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            using (Lucene.Index.IndexWriter w = Writer(dir, new Lucene99HnswVectorsFormat(), false))
            {
                AddSegments(w, 2);
                opens.Clear();
                w.ForceMerge(1);
            }

            AssertEquals(opens.ToString(), ListUtils.Of(), SequentialOpens(opens));
        }
    }

    /// <summary>
    /// Nothing is opened again when the input already serves sequential reads.
    /// </summary>
    public virtual void TestNoSecondInputWhenNotNeeded()
    {
        AssertNoSecondInput(true, IOContext.DEFAULT.WithHints(DataAccessHint.SEQUENTIAL));
        AssertNoSecondInput(false, IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM, NoReuseHint.INSTANCE));
    }

    private static void AssertNoSecondInput(bool advises, IOContext context)
    {
        RecordingDirectory dir = new RecordingDirectory(NewDirectory(), new CopyOnWriteArrayList<Open>(), advises);
        using (dir)
        using (DirectoryReader reader = OpenReader(dir, new Lucene99HnswVectorsFormat()))
        using (FlatVectorsReader flat = FlatReader(dir, reader, context))
        {
            dir.opens.Clear();
            AssertSame(flat, flat.GetMergeInstance());
            AssertEquals(dir.opens.ToString(), ListUtils.Of(), dir.opens);
        }
    }

    /// <summary>
    /// The sequential input keeps the caller's hints and only changes the access.
    /// </summary>
    public virtual void TestSequentialInputKeepsTheCallerHints()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        IOContext context = IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM, NoReuseHint.INSTANCE, CallerHint.INSTANCE);
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        using (DirectoryReader reader = OpenReader(dir, new Lucene99HnswVectorsFormat()))
        using (FlatVectorsReader flat = FlatReader(dir, reader, context))
        {
            opens.Clear();
            AssertNotSame(flat, flat.GetMergeInstance());
            IList<Open> sequential = SequentialOpens(opens);
            AssertEquals(opens.ToString(), 1, sequential.Count);
            ISet<object> hints = sequential[0].context.Hints();
            AssertTrue(hints.ToString(), hints.Contains(CallerHint.INSTANCE));
            AssertTrue(hints.ToString(), hints.Contains(NoReuseHint.INSTANCE));
            AssertFalse(hints.ToString(), hints.Contains(DataAccessHint.RANDOM));
        }
    }

    private enum CallerHint
    {
        INSTANCE
    }

    /// <summary>
    /// Merges and sequential values share one input, kept until the reader closes.
    /// </summary>
    public virtual void TestOneSequentialInputUntilTheReaderCloses()
    {
        foreach (KnnVectorsFormat format in Formats())
        {
            IList<Open> opens = new CopyOnWriteArrayList<Open>();
            IList<Open> sequential;
            using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
            using (DirectoryReader reader = OpenReader(dir, format))
            {
                KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader();
                opens.Clear();

                FloatVectorValues random = vectors.GetFloatVectorValues("field", DataAccessHint.RANDOM);
                AssertEquals(opens.ToString(), ListUtils.Of(), SequentialOpens(opens));

                FloatVectorValues values = vectors.GetFloatVectorValues("field", DataAccessHint.SEQUENTIAL);
                sequential = SequentialOpens(opens);
                AssertEquals(opens.ToString(), 1, sequential.Count);
                AssertEquals(random.Size(), values.Size());
                for (int ord = 0; ord < random.Size(); ord++)
                {
                    AssertArrayEquals(random.VectorValue(ord), values.VectorValue(ord), 0F);
                }

                KnnVectorsReader field = vectors.UnwrapReaderForField("field");
                field.GetMergeInstance().FinishMerge();
                AssertEquals(DIM, field.GetMergeInstance().GetFloatVectorValues("field").Dimension());
                AssertEquals(opens.ToString(), 1, SequentialOpens(opens).Count);
                AssertFalse("kept while the reader is open", sequential[0].closed);
            }

            AssertTrue("closed with the reader", sequential[0].closed);
        }

    }

    public virtual void TestNoSecondInputOnceClosed()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        using (DirectoryReader reader = OpenReader(dir, new Lucene99HnswVectorsFormat()))
        {
            FlatVectorsReader flat = FlatReader(dir, reader, IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM, NoReuseHint.INSTANCE));
            flat.Dispose();
            opens.Clear();
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => flat.GetMergeInstance());
            AssertEquals(opens.ToString(), ListUtils.Of(), SequentialOpens(opens));
        }
    }

    public virtual void TestFailedOpenIsRetried()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        AtomicBoolean fail = new AtomicBoolean();
        Lucene.Store.Directory dir = new AnonymousRecordingDirectory(fail, opens);
        using (dir)
        using (DirectoryReader reader = OpenReader(dir, new Lucene99HnswVectorsFormat()))
        {
            KnnVectorsReader vectors = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("field");
            opens.Clear();
            fail.Set(true);
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => vectors.GetMergeInstance());
            AssertEquals(opens.ToString(), ListUtils.Of(), SequentialOpens(opens));
            fail.Set(false);

            vectors.GetMergeInstance();
            AssertEquals(opens.ToString(), 1, SequentialOpens(opens).Count);
        }

        AssertTrue("closed with the reader", opens.GetLast().closed);
    }

    private sealed class AnonymousRecordingDirectory(AtomicBoolean fail, IList<Open> opens) : RecordingDirectory(NewDirectory(), opens)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (fail.Get() && name.EndsWith(".vec") && context.Hints().Contains(DataAccessHint.SEQUENTIAL))
            {
                throw new System.IO.IOException("injected");
            }

            return base.OpenInput(name, context);
        }
    }

    private static Lucene.Index.IndexWriter Writer(Lucene.Store.Directory dir, KnnVectorsFormat format, bool compound)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
        iwc.SetUseCompoundFile(compound);
        return new Lucene.Index.IndexWriter(dir, iwc);
    }

    private static void AddSegments(Lucene.Index.IndexWriter w, int segments)
    {
        for (int segment = 0; segment < segments; segment++)
        {
            for (int i = 0; i < 16; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("field", Vector(), VectorSimilarityFunction.DOT_PRODUCT));
                w.AddDocument(doc);
            }

            w.Commit();
        }
    }

    /// <summary>
    /// Opens a reader over a single segment of vectors.
    /// </summary>
    private static DirectoryReader OpenReader(Lucene.Store.Directory dir, KnnVectorsFormat format)
    {
        using (Lucene.Index.IndexWriter w = Writer(dir, format, false))
        {
            AddSegments(w, 1);
        }

        return DirectoryReader.Open(dir);
    }

    /// <summary>
    /// A flat vectors reader over the vectors of the only segment, opened with {@code context}.
    /// </summary>
    private static FlatVectorsReader FlatReader(Lucene.Store.Directory dir, DirectoryReader reader, IOContext context)
    {
        SegmentReader segment = (SegmentReader)GetOnlyLeafReader(reader);
        string segmentName = segment.GetSegmentInfo().info.name;
        string vectorData = segment.GetSegmentInfo().Files().Stream().Filter(f => f.EndsWith("." + Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION)).FindFirst().OrElseThrow();
        // the per-field suffix, between the segment name and the extension
        string suffix = vectorData.SubstringFromTo(segmentName.Length + 1, vectorData.LastIndexOf('.'));
        SegmentReadState state = new SegmentReadState(dir, segment.GetSegmentInfo().info, segment.GetFieldInfos(), context, suffix);
        return new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer()).FieldsReader(state);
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
    /// The opens of the vector data for sequential reads, other than integrity checks.
    /// </summary>
    private static IList<Open> SequentialOpens(IList<Open> opens)
    {
            // integrity checks read a file once, front to back, and say so with READONCE
        return opens.Stream().Filter(o => o.name.EndsWith(".vec")).Filter(o => o.context.Hints().Contains(DataAccessHint.SEQUENTIAL)).Filter(o => o.context.Hints().Contains(ReadOnceHint.INSTANCE) == false).ToList();
    }

    /// <summary>
    /// One {@link Directory#openInput} call.
    /// </summary>
    private sealed class Open
    {
        internal readonly string name;
        internal readonly IOContext context;
        internal volatile bool closed;
        // whether the input was sliced, which is how vectors are read
        internal volatile bool read;

        internal Open(string name, IOContext context)
        {
            this.name = name;
            this.context = context;
        }

        public override string ToString()
        {
            return name + context.Hints() + (closed ? " closed" : "") + (read ? " read" : "");
        }
    }

    /// <summary>
    /// Records opens. Its inputs are efficient for a context like memory-mapped inputs using {@link
    /// MMapDirectory#ADVISE_BY_CONTEXT}, or for every context.
    /// </summary>
    private class RecordingDirectory : FilterDirectory
    {
        internal readonly IList<Open> opens;
        private readonly bool advises;

        internal RecordingDirectory(Lucene.Store.Directory @in, IList<Open> opens) : this(@in, opens, true)
        {
        }

        internal RecordingDirectory(Lucene.Store.Directory @in, IList<Open> opens, bool advises) : base(@in)
        {
            this.opens = opens;
            this.advises = advises;
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            Open open = new Open(name, context);
            opens.Add(open);
            return new RecordingIndexInput(base.OpenInput(name, context), open, context, advises);
        }
    }

    private sealed class RecordingIndexInput : FilterIndexInput
    {
        private readonly Open open;
        // the context the pages of this input were advised with
        private readonly IOContext context;
        private readonly bool advises;

        internal RecordingIndexInput(IndexInput @in, Open open, IOContext context, bool advises) : base("Recording(" + open.name + ")", @in)
        {
            this.open = open;
            this.context = context;
            this.advises = advises;
        }

        public override bool IsEfficientFor(IOContext other)
        {
            if (advises == false)
            {
                return true;
            }

            ReadAdvice advice = MMapDirectory.ADVISE_BY_CONTEXT.Apply(open.name, context).OrElseThrow();
            ReadAdvice otherAdvice = MMapDirectory.ADVISE_BY_CONTEXT.Apply(open.name, other).OrElseThrow();
            return advice == ReadAdvice.NORMAL || otherAdvice == ReadAdvice.NORMAL || advice == otherAdvice;
        }

        public override void Dispose()
        {
            open.closed = true;
            @in.Dispose();
        }

        public override IndexInput Clone()
        {
            return new RecordingIndexInput(@in.Clone(), open, context, advises);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            open.read = true;
            return new RecordingIndexInput(@in.Slice(sliceDescription, offset, length), open, context, advises);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length, IOContext context)
        {
            open.read = true;
            return new RecordingIndexInput(@in.Slice(sliceDescription, offset, length, context), open, context, advises);
        }
    }
}

using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Codecs;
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

namespace Lucene.Index;
/// <summary>
/// Stored fields read at random get a second input for sequential reads, shared by merges and closed
/// with the reader.
/// </summary>
public class TestStoredFieldsMergeReadAdvice : LuceneTestCase
{
    public virtual void TestMergeOpensTheStoredFieldsAgain()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        IList<Open> sequential;
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        using (Lucene.Index.IndexWriter w = Writer(dir))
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
            }
        }
        foreach (Open open in sequential)
        {

            AssertTrue("closed with the reader: " + open, open.closed);
        }
    }

    public virtual void TestDataIsWrittenSequentiallyAndNotReused()
    {
        IList<IOContext> dataWrites = new List<IOContext>();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory(dataWrites))
        using (Lucene.Index.IndexWriter w = Writer(dir))
        {
            AddSegments(w, 2);

            w.ForceMerge(1);
        }

        AssertEquals("two flushes and a merge: " + dataWrites, 3, dataWrites.Count);
        foreach (IOContext context in dataWrites)
        {
            AssertTrue(context.ToString(), context.Hints().Contains(DataAccessHint.SEQUENTIAL));
            AssertTrue(context.ToString(), context.Hints().Contains(NoReuseHint.INSTANCE));
        }
    }

    private sealed class AnonymousFilterDirectory(IList<IOContext> dataWrites) : FilterDirectory(NewDirectory())
    {
        public override Lucene.Store.IndexOutput CreateOutput(string name, IOContext context)
        {
            if (name.EndsWith(".fdt"))
            {
                dataWrites.Add(context);
            }

            return base.CreateOutput(name, context);
        }
    }

    /// <summary>
    /// Merges share one input, kept until the reader closes.
    /// </summary>
    public virtual void TestOneSequentialInputUntilTheReaderCloses()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        IList<Open> sequential;
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        using (DirectoryReader reader = OpenReader(dir))
        {
            StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
            opens.Clear();

            fields.GetMergeInstance().FinishMerge();
            fields.GetMergeInstance();
            sequential = SequentialOpens(opens);
            AssertEquals(opens.ToString(), 1, sequential.Count);
            AssertFalse("kept while the reader is open", sequential[0].closed);

        }

        AssertTrue("closed with the reader", sequential[0].closed);
    }

    /// <summary>
    /// Nothing is opened again when the input already serves sequential reads.
    /// </summary>
    public virtual void TestNoSecondInputWhenNotNeeded()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens, false))
        using (DirectoryReader reader = OpenReader(dir))
        {
            StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
            opens.Clear();
            fields.GetMergeInstance();
            AssertEquals(opens.ToString(), ListUtils.Of(), opens);
        }
    }

    public virtual void TestFailedOpenIsRetried()
    {
        IList<Open> opens = new CopyOnWriteArrayList<Open>();
        AtomicBoolean fail = new AtomicBoolean();
        Lucene.Store.Directory dir = new AnonymousRecordingDirectory(fail, opens);
        using (dir)
        using (DirectoryReader reader = OpenReader(dir))
        {
            StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
            opens.Clear();

            fail.Set(true);
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => fields.GetMergeInstance());
            AssertEquals(opens.ToString(), ListUtils.Of(), SequentialOpens(opens));
            fail.Set(false);
            fields.GetMergeInstance();
            AssertEquals(opens.ToString(), 1, SequentialOpens(opens).Count);
        }

        AssertTrue("closed with the reader", opens.GetLast().closed);
    }

    private sealed class AnonymousRecordingDirectory(AtomicBoolean fail, IList<Open> opens) : RecordingDirectory(NewDirectory(), opens)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (fail.Get() && name.EndsWith(".fdt") && context.Hints().Contains(DataAccessHint.SEQUENTIAL))
            {
                throw new System.IO.IOException("injected");
            }

            return base.OpenInput(name, context);
        }
    }

    private static Lucene.Index.IndexWriter Writer(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetUseCompoundFile(false);
        return new Lucene.Index.IndexWriter(dir, iwc);
    }

    private static void AddSegments(Lucene.Index.IndexWriter w, int segments)
    {
        for (int segment = 0; segment < segments; segment++)
        {
            for (int i = 0; i < 64; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StoredField("field", "value " + i));
                w.AddDocument(doc);
            }

            w.Commit();
        }
    }

    /// <summary>
    /// Opens a reader over a single segment of stored fields.
    /// </summary>
    private static DirectoryReader OpenReader(Lucene.Store.Directory dir)
    {
        using (Lucene.Index.IndexWriter w = Writer(dir))
        {
            AddSegments(w, 1);
        }

        return DirectoryReader.Open(dir);
    }

    /// <summary>
    /// The opens of the data file for sequential reads, other than integrity checks.
    /// </summary>
    private static IList<Open> SequentialOpens(IList<Open> opens)
    {
        IList<Open> sequential = opens.Stream().Filter(o => o.name.EndsWith(".fdt")).Filter(o => o.context.Hints().Contains(DataAccessHint.SEQUENTIAL)).Filter(o => o.context.Hints().Contains(ReadOnceHint.INSTANCE) == false).ToList();
        foreach (Open open in sequential)
        {
            AssertTrue(open.ToString(), open.context.Hints().Contains(NoReuseHint.INSTANCE));
            AssertEquals(open.ToString(), IOContext.Context.MERGE, open.context.DoContext());
        }

        return sequential;
    }

    /// <summary>
    /// One {@link Directory#openInput} call.
    /// </summary>
    private sealed class Open
    {
        internal readonly string name;
        internal readonly IOContext context;
        internal volatile bool closed;

        internal Open(string name, IOContext context)
        {
            this.name = name;
            this.context = context;
        }

        public override string ToString()
        {
            return name + context.Hints() + (closed ? " closed" : "");
        }
    }

    /// <summary>
    /// Records opens. Its inputs are efficient for a context like memory-mapped inputs using {@link
    /// MMapDirectory#ADVISE_BY_CONTEXT}, or for every context.
    /// </summary>
    private class RecordingDirectory : FilterDirectory
    {
        private readonly IList<Open> opens;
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
            return new RecordingIndexInput(@in.Slice(sliceDescription, offset, length), open, context, advises);
        }
    }
}

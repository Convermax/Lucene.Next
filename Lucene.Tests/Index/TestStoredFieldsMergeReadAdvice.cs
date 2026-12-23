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
/// A merge reads stored fields front to back, while searches read them at random, and read advice
/// applies to a whole mapping. So a merge opens the data file for itself instead of re-advising the
/// one searches are reading.
/// </summary>
public class TestStoredFieldsMergeReadAdvice : LuceneTestCase
{
    public virtual void TestMergeOpensItsOwnStoredFields()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.GetDefaultCodec()); // the merge advice is the default format's
            iwc.SetUseCompoundFile(false); // so the directory sees the data file by name
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    for (int i = 0; i < 64; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new StoredField("field", "value " + i));
                        w.AddDocument(doc);
                    }

                    w.Commit();
                }

                // searches open the segments first, so the merge finds readers advised for random access
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    AssertEquals(2, reader.Leaves().Count);
                    opens.Clear();
                    w.ForceMerge(1);

                    // the merge is over, so what it opened is gone even though the segments are still open
                    IList<Open> sequential = SequentialOpens(opens);
                    AssertFalse("the merge never opened stored fields for itself: " + opens, sequential.IsEmpty());
                    foreach (Open open in sequential)
                    {
                        AssertTrue("the merge kept its stored fields open: " + open, open.Closed());
                    }
                }
            }

            AssertEquals("the merge re-advised the stored fields searches are reading: " + opens, ListUtils.Of(), opens.Advised());
        }
    }

    /// <summary>
    /// The data file is written front to back and, as it is read, not reused.
    /// </summary>
    public virtual void TestDataIsWrittenSequentiallyAndNotReused()
    {
        IList<IOContext> dataWrites = new List<IOContext>();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory(dataWrites))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            iwc.SetUseCompoundFile(false);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int segment = 0; segment < 2; segment++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StoredField("field", "value " + segment));
                    w.AddDocument(doc);
                    w.Commit();
                }

                w.ForceMerge(1);
            }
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
    /// Nothing depends on the hook: finishing twice, or never, still leaves the mapping sound.
    /// </summary>
    public virtual void TestTheHookIsAHint()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            WriteDocuments(dir);
            IList<Open> mapped;
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
                opens.Clear();

                StoredFieldsReader first = fields.GetMergeInstance();
                StoredFieldsReader second = fields.GetMergeInstance();
                mapped = SequentialOpens(opens);
                AssertEquals("one mapping for both merge instances: " + opens, 1, mapped.Count);

                // twice from one instance, and once from a reader that is not a merge instance
                first.FinishMerge();
                first.FinishMerge();
                fields.FinishMerge();
                AssertFalse("still held by the second instance: " + opens, mapped[0].Closed());

                second.FinishMerge();
                AssertTrue("released by the last instance: " + opens, mapped[0].Closed());
            }
        }
    }

    /// <summary>
    /// A merge instance nobody finishes, the way an abandoned merge leaves one behind.
    /// </summary>
    public virtual void TestTheMappingIsClosedWithTheReader()
    {
        Opens opens = new Opens();
        using (Lucene.Store.Directory dir = new RecordingDirectory(NewDirectory(), opens))
        {
            WriteDocuments(dir);
            IList<Open> mapped;
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
                opens.Clear();

                AssertNotNull(fields.GetMergeInstance());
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
            WriteDocuments(dir);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                StoredFieldsReader fields = ((CodecReader)GetOnlyLeafReader(reader)).GetFieldsReader();
                opens.Clear();

                failMergeOpens.Set(true);
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => fields.GetMergeInstance());
                AssertEquals("a failed open maps nothing: " + opens, ListUtils.Of(), SequentialOpens(opens));

                failMergeOpens.Set(false);
                StoredFieldsReader merging = fields.GetMergeInstance();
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
            if (failMergeOpens.Get() && name.EndsWith(".fdt") && context.DoContext() == IOContext.Context.MERGE)
            {
                throw new System.IO.IOException("injected");
            }

            return base.OpenInput(name, context);
        }
    }

    private static void WriteDocuments(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(TestUtil.GetDefaultCodec()); // the merge advice is the default format's
        iwc.SetUseCompoundFile(false); // so the directory sees the data file by name
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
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
    /// The opens a merge made for itself: the data file, asked for front to back.
    /// </summary>
    private static IList<Open> SequentialOpens(Opens opens)
    {
        IList<Open> sequential = new List<Open>();
        foreach (Open open in opens.All())
        {
            // integrity checks read a file once, front to back, and say so with READONCE
            if (open.Name().EndsWith(".fdt") && open.Hint() == DataAccessHint.SEQUENTIAL && open.Hints().Contains(ReadOnceHint.INSTANCE) == false)
            {
                AssertTrue("a merge reads the data file once and does not come back: " + open, open.Hints().Contains(NoReuseHint.INSTANCE));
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

        public override string ToString()
        {
            return name + " [hint=" + Hint() + " closed=" + JavaText.Format(closed) + "]";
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
            return new RecordingIndexInput(@in.Slice(sliceDescription, offset, length), name, open, opens);
        }
    }
}

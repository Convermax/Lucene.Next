using Lucene.Codecs;
using Lucene.Codecs.Lucene90.Compressing;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Search;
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
using static System.MatcherAssert.Matchers;
using static System.MatcherAssert;

namespace Lucene.Index;
public class TestSortingStoredFieldsConsumer : LuceneTestCase
{
    /// <summary>
    /// Verifies that when no stored fields are written, flushing the {@link
    /// SortingStoredFieldsConsumer} skips per-document seeks and reads on the stored fields file. Only
    /// the initial seek for checksum retrieval should occur.
    /// </summary>
    public virtual void TestFlushWithNoStoredFieldsSkipsPerDocumentSeeks()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            Codec codec = iwc.GetCodec();
            Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, null, "_0", -1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
            AtomicInt32 numSeeks = new AtomicInt32();
            Lucene.Store.Directory trackingDir = new AnonymousFilterDirectory(dir, numSeeks);
            SortingStoredFieldsConsumer consumer = new SortingStoredFieldsConsumer(codec, trackingDir, si);
            int numDocs = TestUtil.NextInt(Random(), 1, 100);
            for (int i = 0; i < numDocs; i++)
            {
                consumer.StartDocument(i);
                consumer.FinishDocument();
            }

            consumer.Finish(numDocs);
            si.SetMaxDoc(numDocs);
            SegmentWriteState state = new SegmentWriteState(null, dir, si, new FieldInfos(new FieldInfo[0]), null, IOContext.Flush(new FlushInfo(numDocs, 10)));
            // Identity mapping: doc order is unchanged
            Lucene.Index.Sorter.DocMap identityMap = new AnonymousDocMap(numDocs);
            consumer.Flush(state, identityMap);
            using (StoredFieldsReader reader = codec.StoredFieldsFormat().FieldsReader(dir, si, state.fieldInfos, IOContext.READONCE))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document document = reader.Document(i);
                    AssertNotNull(document);
                    AssertTrue(document.GetFields().IsEmpty());
                }
            }

            AssertEquals("Expected only 1 seek (for checksum retrieval), not one per document", 1, numSeeks.Get());
        }
    }

    private sealed class AnonymousFilterIndexInput : FilterIndexInput
    {
        private readonly AtomicInt32 numSeeks;

        public AnonymousFilterIndexInput(string resourceDescription, IndexInput @in, AtomicInt32 numSeeks) : base(resourceDescription, @in)
        {
            this.numSeeks = numSeeks;
        }

        public override void Seek(long pos)
        {
            numSeeks.IncrementAndGet();
            base.Seek(pos);
        }
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        private readonly AtomicInt32 numSeeks;

        public AnonymousFilterDirectory(Lucene.Store.Directory @in, AtomicInt32 numSeeks) : base(@in)
        {
            this.numSeeks = numSeeks;
        }

        public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
        {
            if (name.Contains(Lucene90CompressingStoredFieldsWriter.FIELDS_EXTENSION))
            {
                return new AnonymousFilterIndexInput(name, base.OpenInput(name, context), numSeeks);
            }

            return base.OpenInput(name, context);
        }
    }

    private sealed class AnonymousDocMap : Lucene.Index.Sorter.DocMap
    {
        public override int OldToNew(int docID)
        {
            return docID;
        }

        public override int NewToOld(int docID)
        {
            return docID;
        }

        public override int Size()
        {
            return numDocs;
        }

        private readonly int numDocs;
        public AnonymousDocMap(int numDocs)
        {
            this.numDocs = numDocs;
        }
    }

    /// <summary>
    /// The temporary stored fields are read back on the flushing thread only, so their index must be
    /// opened read-once to let directories confine it to that thread.
    /// </summary>
    public virtual void TestTempFilesOpenedReadOnce()
    {
        IList<IOContext> tempIndexOpens = new List<IOContext>();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory1(tempIndexOpens))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < 10; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("sort", 10 - i));
                    doc.Add(new StoredField("stored", i));
                    FieldType withVectors = new FieldType(TextField.TYPE_NOT_STORED);
                    withVectors.SetStoreTermVectors(true);
                    doc.Add(new Lucene.Document.Field("vectors", "a b c", withVectors));
                    writer.AddDocument(doc);
                }

                writer.Commit();
            }
        }

        AssertEquals(4, tempIndexOpens.Count); // fdx, fdt, tvx and tvd
        foreach (IOContext context in tempIndexOpens)
        {
            AssertThat(context.Hints(), HasItems<object>(ReadOnceHint.INSTANCE, DataAccessHint.RANDOM));
        }
    }

    private sealed class AnonymousFilterDirectory1(IList<IOContext> tempIndexOpens) : FilterDirectory(new ByteBuffersDirectory())
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (name.EndsWith(".tmp") && name.Matches(".*\\.(fdx|fdt|tvx|tvd)__.*"))
            {
                tempIndexOpens.Add(context);
            }

            return base.OpenInput(name, context);
        }
    }
}
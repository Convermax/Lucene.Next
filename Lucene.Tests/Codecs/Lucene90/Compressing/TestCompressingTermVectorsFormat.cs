using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.TermsEnum;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Index;
using Lucene.Util;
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

namespace Lucene.Codecs.Lucene90.Compressing;
public class TestCompressingTermVectorsFormat : BaseTermVectorsFormatTestCase
{
    protected override Codec GetCodec()
    {
        if (TEST_NIGHTLY)
        {
            return CompressingCodec.RandomInstance(Random());
        }
        else
        {
            return CompressingCodec.ReasonableInstance(Random());
        }
    }

    public virtual void TestDictionaryReuse()
    {
        FieldType type = new FieldType(TextField.TYPE_NOT_STORED);
        type.SetStoreTermVectors(true);
        type.Freeze();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(new LZ4WithPresetCompressingCodec(4096, 2, false, 8)).SetMaxBufferedDocs(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(Lucene.Index.IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB).SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                string[] values = new string[] { "a".Repeat(128), "b".Repeat(128), null, "c".Repeat(128), "d".Repeat(128), "e".Repeat(128) };
                foreach (string value in values)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (value != null)
                    {
                        doc.Add(new Lucene.Document.Field("text", value, type));
                    }

                    writer.AddDocument(doc);
                }

                using (DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(1, reader.Leaves().Count);
                    var vectors = reader.TermVectors();
                    // Docs 0 and 1 share one chunk; docs 2 (empty) and 3 share the next; docs 4 and 5 share
                    // the next.
                    foreach (int doc in new int[] { 0, 1, 2, 3, 4, 5, 3, 0, 2, 3 })
                    {
                        Terms terms = vectors.Get(doc, "text");
                        if (values[doc] == null)
                        {
                            AssertNull(terms);
                        }
                        else
                        {
                            AssertNotNull(terms);
                            Lucene.Index.TermsEnum iterator = terms.GetEnumerator();
                            AssertEquals(new BytesRef(values[doc]), iterator.Next());
                            AssertNull(iterator.Next());
                        }
                    }
                }
            }
        }
    }

    // https://issues.apache.org/jira/browse/LUCENE-5156
    public virtual void TestNoOrds()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        doc.Add(new Lucene.Document.Field("foo", "this is a test", ft));
        iw.AddDocument(doc);
        LeafReader ir = GetOnlyLeafReader(iw.GetReader());
        Terms terms = ir.TermVectors().Get(0, "foo");
        AssertNotNull(terms);
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(new BytesRef("this")));
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => termsEnum.Ord());
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => termsEnum.SeekExact(0)));
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// writes some tiny segments with incomplete compressed blocks, and ensures merge recompresses
    /// them.
    /// </summary>
    public virtual void TestChunkCleanup()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMergePolicy(NoMergePolicy.INSTANCE);
        // we have to enforce certain things like maxDocsPerChunk to cause dirty chunks to be created
        // by this test.
        iwConf.SetCodec(CompressingCodec.RandomInstance(Random(), 4 * 1024, 4, false, 8));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwConf);
        Lucene.Index.DirectoryReader ir = DirectoryReader.Open(iw);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document subdoc = new Lucene.Document.Document();
            FieldType subft = new FieldType(TextField.TYPE_NOT_STORED);
            subft.SetStoreTermVectors(true);
            subdoc.Add(new Lucene.Document.Field("text", "not very long at all", subft));
            iw.AddDocument(subdoc);
            // force flush
            Lucene.Index.DirectoryReader subir2 = DirectoryReader.OpenIfChanged(ir);
            AssertNotNull(subir2);
            ir.Dispose();
            ir = subir2;
            // examine dirty counts:
            foreach (LeafReaderContext leaf in subir2.Leaves())
            {
                CodecReader subsr = (CodecReader)(leaf.Reader());
                Lucene90CompressingTermVectorsReader subreader = (Lucene90CompressingTermVectorsReader)(subsr.GetTermVectorsReader());
                AssertTrue(subreader.GetNumDirtyDocs() > 0);
                AssertEquals(1, subreader.GetNumDirtyChunks());
            }
        }

        iw.GetConfig().SetMergePolicy(NewLogMergePolicy());
        iw.ForceMerge(1);
        // add one more doc and merge again
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        doc.Add(new Lucene.Document.Field("text", "not very long at all", ft));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        Lucene.Index.DirectoryReader ir2 = DirectoryReader.OpenIfChanged(ir);
        AssertNotNull(ir2);
        ir.Dispose();
        ir = ir2;
        CodecReader sr = (CodecReader)(GetOnlyLeafReader(ir));
        Lucene90CompressingTermVectorsReader reader = (Lucene90CompressingTermVectorsReader)(sr.GetTermVectorsReader());
        // at most 2: the 5 chunks from 5 doc segment will be collapsed into a single chunk
        AssertTrue(reader.GetNumDirtyChunks() <= 2);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }
}
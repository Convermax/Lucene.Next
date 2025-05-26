using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Compressing;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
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

    // https://issues.apache.org/jira/browse/LUCENE-5156
    public virtual void TestNoOrds()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("foo", "this is a test", ft));
        iw.AddDocument(doc);
        LeafReader ir = GetOnlyLeafReader(iw.GetReader());
        Terms terms = ir.TermVectors().Get(0, "foo");
        AssertNotNull(terms);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(new BytesRef("this")));
        ExpectThrows(typeof(NotSupportedException), termsEnum.Ord());
        ExpectThrows(typeof(NotSupportedException), (() => termsEnum.SeekExact(0)));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwConf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwConf.SetMergePolicy(NoMergePolicy.INSTANCE);
        // we have to enforce certain things like maxDocsPerChunk to cause dirty chunks to be created
        // by this test.
        iwConf.SetCodec(CompressingCodec.RandomInstance(Random(), 4 * 1024, 4, false, 8));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwConf);
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(iw);
        for (int i = 0; i < 5; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
            ft.SetStoreTermVectors(true);
            doc.Add(new Org.Apache.Lucene.Document.Field("text", "not very long at all", ft));
            iw.AddDocument(doc);
            // force flush
            Org.Apache.Lucene.Index.DirectoryReader ir2 = DirectoryReader.OpenIfChanged(ir);
            AssertNotNull(ir2);
            ir.Dispose();
            ir = ir2;
            // examine dirty counts:
            foreach (LeafReaderContext leaf in ir2.Leaves())
            {
                CodecReader sr = (CodecReader)(leaf.Reader());
                Lucene90CompressingTermVectorsReader reader = (Lucene90CompressingTermVectorsReader)(sr.GetTermVectorsReader());
                AssertTrue(reader.GetNumDirtyDocs() > 0);
                AssertEquals(1, reader.GetNumDirtyChunks());
            }
        }

        iw.GetConfig().SetMergePolicy(NewLogMergePolicy());
        iw.ForceMerge(1);
        // add one more doc and merge again
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetStoreTermVectors(true);
        doc.Add(new Org.Apache.Lucene.Document.Field("text", "not very long at all", ft));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = DirectoryReader.OpenIfChanged(ir);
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
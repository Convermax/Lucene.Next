using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestOmitPositions : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field f = NewField("foo", "this is a test test", ft);
        doc.Add(f);
        for (int i = 0; i < 100; i++)
        {
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        AssertNotNull(MultiTerms.GetTermPostingsEnum(reader, "foo", new BytesRef("test")));
        PostingsEnum de = TestUtil.Docs(Random(), reader, "foo", new BytesRef("test"), null, PostingsEnum.FREQS);
        while (de.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(2, de.Freq());
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Tests whether the DocumentWriter correctly enable the
    // omitTermFreqAndPositions bit in the FieldInfo
    public virtual void TestPositions()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // f1: docs only
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS);
        Org.Apache.Lucene.Document.Field f1 = NewField("f1", "This field has docs only", ft);
        d.Add(f1);
        FieldType ft2 = new FieldType(TextField.TYPE_NOT_STORED);
        ft2.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        // f2: docs and freqs
        Org.Apache.Lucene.Document.Field f2 = NewField("f2", "This field has docs and freqs", ft2);
        d.Add(f2);
        FieldType ft3 = new FieldType(TextField.TYPE_NOT_STORED);
        ft3.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        // f3: docs/freqs/positions
        Org.Apache.Lucene.Document.Field f3 = NewField("f3", "This field has docs and freqs and positions", ft3);
        d.Add(f3);
        writer.AddDocument(d);
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.GetFieldInfos();
        // docs + docs = docs
        AssertEquals(IndexOptions.DOCS, fi.FieldInfo("f1").GetIndexOptions());
        // docs/freqs + docs/freqs = docs/freqs
        AssertEquals(IndexOptions.DOCS_AND_FREQS, fi.FieldInfo("f2").GetIndexOptions());
        // docs/freqs/pos + docs/freqs/pos = docs/freqs/pos
        AssertEquals(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, fi.FieldInfo("f3").GetIndexOptions());
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoPrx(Org.Apache.Lucene.Store.Directory dir)
    {
        string[] files = dir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            AssertFalse(files[i].EndsWith(".prx"));
            AssertFalse(files[i].EndsWith(".pos"));
        }
    }

    // Verifies no *.prx exists when all fields omit term positions:
    public virtual void TestNoPrxFile()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(3).SetMergePolicy(NewLogMergePolicy()));
        LogMergePolicy lmp = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
        lmp.SetMergeFactor(2);
        lmp.SetNoCFSRatio(0.0);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field f1 = NewField("f1", "This field has term freqs", ft);
        d.Add(f1);
        for (int i = 0; i < 30; i++)
            writer.AddDocument(d);
        writer.Commit();
        AssertNoPrx(ram);
        writer.Dispose();
        ram.Dispose();
    }
}
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Core;
public class TestKeywordAnalyzer : BaseTokenStreamTestCase
{
    private Lucene.Store.Directory directory;
    private IndexReader reader;
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        analyzer = new SimpleAnalyzer();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, new Lucene.Index.IndexWriterConfig(analyzer));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("partnum", "Q36", Field.Store.YES));
        doc.Add(new TextField("description", "Illidium Space Modulator", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        reader = DirectoryReader.Open(directory);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(analyzer, reader, directory);
        base.Dispose();
    }

    public virtual void TestMultipleDocument()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Analyzer analyzer = new KeywordAnalyzer();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("partnum", "Q36", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("partnum", "Q37", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        PostingsEnum td = TestUtil.Docs(Random(), reader, "partnum", new BytesRef("Q36"), null, 0);
        AssertTrue(td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        td = TestUtil.Docs(Random(), reader, "partnum", new BytesRef("Q37"), null, 0);
        AssertTrue(td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        analyzer.Dispose();
    }

    // LUCENE-1441
    public virtual void TestOffsets()
    {
        using (Analyzer analyzer = new KeywordAnalyzer())
        using (TokenStream stream = analyzer.TokenStream("field", new System.IO.StringReader("abcd")))
        {
            OffsetAttribute offsetAtt = stream.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            stream.Reset();
            AssertTrue(stream.IncrementToken());
            AssertEquals(0, offsetAtt.StartOffset());
            AssertEquals(4, offsetAtt.EndOffset());
            AssertFalse(stream.IncrementToken());
            stream.End();
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new KeywordAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Search.Similarities;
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

namespace Lucene.Search.Similarities;
public class TestRawTFSimilarity : BaseSimilarityTestCase
{
    private Lucene.Store.Directory directory;
    private IndexReader indexReader;
    private IndexSearcher indexSearcher;
    protected override Similarity GetSimilarity(Random random)
    {
        return new RawTFSimilarity();
    }

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        using (Lucene.Index.IndexWriter indexWriter = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig()))
        {
            Lucene.Document.Document document1 = new Lucene.Document.Document();
            Lucene.Document.Document document2 = new Lucene.Document.Document();
            Lucene.Document.Document document3 = new Lucene.Document.Document();
            document1.Add(LuceneTestCase.NewTextField("test", "one", Field.Store.YES));
            document2.Add(LuceneTestCase.NewTextField("test", "two two", Field.Store.YES));
            document3.Add(LuceneTestCase.NewTextField("test", "three three three", Field.Store.YES));
            indexWriter.AddDocument(document1);
            indexWriter.AddDocument(document2);
            indexWriter.AddDocument(document3);
            indexWriter.Commit();
        }

        indexReader = DirectoryReader.Open(directory);
        indexSearcher = NewSearcher(indexReader);
        indexSearcher.SetSimilarity(new RawTFSimilarity());
    }

    public override void TearDown()
    {
        IOUtils.Dispose(indexReader, directory);
        base.TearDown();
    }

    public virtual void TestOne()
    {
        ImplTest("one", 1F);
    }

    public virtual void TestTwo()
    {
        ImplTest("two", 2F);
    }

    public virtual void TestThree()
    {
        ImplTest("three", 3F);
    }

    private void ImplTest(string text, float expectedScore)
    {
        Query query = new TermQuery(new Term("test", text));
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(expectedScore, topDocs.scoreDocs[0].score, 0.0);
    }

    public virtual void TestBoostQuery()
    {
        Query query = new TermQuery(new Term("test", "three"));
        float boost = 14F;
        TopDocs topDocs = indexSearcher.Search(new BoostQuery(query, boost), 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(42F, topDocs.scoreDocs[0].score, 0.0);
    }
}
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestWildcardRandom : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField("field", "", Field.Store.NO);
        doc.Add(field);
        NumberFormat df = new DecimalFormat("000", new DecimalFormatSymbols(Locale.ROOT));
        for (int i = 0; i < 1000; i++)
        {
            field.SetStringValue(df.Format(i));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("TEST: setUp searcher=" + searcher);
        }
    }

    private char N()
    {
        return (char)((0x30 + Random().NextInt(10)));
    }

    private string FillPattern(string wildcardPattern)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < wildcardPattern.Length(); i++)
        {
            switch (wildcardPattern.CharAt(i))
            {
                case 'N':
                    sb.Append(N());
                    break;
                default:
                    sb.Append(wildcardPattern.CharAt(i));
                    break;
            }
        }

        return sb.ToString();
    }

    private void AssertPatternHits(string pattern, int numHits)
    {
        // TODO: run with different rewrites
        string filledPattern = FillPattern(pattern);
        if (VERBOSE)
        {
            System.@out.Println("TEST: run wildcard pattern=" + pattern + " filled=" + filledPattern);
        }

        Query wq = new WildcardQuery(new Term("field", filledPattern));
        TopDocs docs = searcher.Search(wq, 25);
        AssertEquals("Incorrect hits for pattern: " + pattern, numHits, docs.totalHits.Value());
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestWildcards()
    {
        int num = AtLeast(1);
        for (int i = 0; i < num; i++)
        {
            AssertPatternHits("NNN", 1);
            AssertPatternHits("?NN", 10);
            AssertPatternHits("N?N", 10);
            AssertPatternHits("NN?", 10);
        }

        for (int i = 0; i < num; i++)
        {
            AssertPatternHits("??N", 100);
            AssertPatternHits("N??", 100);
            AssertPatternHits("???", 1000);
            AssertPatternHits("NN*", 10);
            AssertPatternHits("N*", 100);
            AssertPatternHits("*", 1000);
            AssertPatternHits("*NN", 10);
            AssertPatternHits("*N", 100);
            AssertPatternHits("N*N", 10);
            // combo of ? and * operators
            AssertPatternHits("?N*", 100);
            AssertPatternHits("N?*", 100);
            AssertPatternHits("*N?", 100);
            AssertPatternHits("*??", 1000);
            AssertPatternHits("*?N", 100);
        }
    }
}
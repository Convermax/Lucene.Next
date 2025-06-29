using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Query;
public class TestQueryAutoStopWordAnalyzer : BaseTokenStreamTestCase
{
    internal string[] variedFieldValues = new[]
    {
        "the",
        "quick",
        "brown",
        "fox",
        "jumped",
        "over",
        "the",
        "lazy",
        "boring",
        "dog"
    };
    internal string[] repetitiveFieldValues = new[]
    {
        "boring",
        "boring",
        "vaguelyboring"
    };
    internal Lucene.Store.Directory dir;
    internal Analyzer appAnalyzer;
    internal IndexReader reader;
    internal QueryAutoStopWordAnalyzer protectedAnalyzer;
    public override void SetUp()
    {
        base.SetUp();
        dir = new ByteBuffersDirectory();
        appAnalyzer = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(appAnalyzer));
        int numDocs = 200;
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            string variedFieldValue = variedFieldValues[i % variedFieldValues.Length];
            string repetitiveFieldValue = repetitiveFieldValues[i % repetitiveFieldValues.Length];
            doc.Add(new TextField("variedField", variedFieldValue, Field.Store.YES));
            doc.Add(new TextField("repetitiveField", repetitiveFieldValue, Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        reader = DirectoryReader.Open(dir);
    }

    public override void Dispose()
    {
        appAnalyzer.Dispose();
        reader.Dispose();
        base.Dispose();
    }

    public virtual void TestNoStopwords()
    {
        // Note: an empty list of fields passed in
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, Collections.EmptyList<string>(), 1);
        TokenStream protectedTokenStream = protectedAnalyzer.TokenStream("variedField", "quick");
        AssertTokenStreamContents(protectedTokenStream, new string[] { "quick" });
        protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        AssertTokenStreamContents(protectedTokenStream, new string[] { "boring" });
        protectedAnalyzer.Dispose();
    }

    public virtual void TestDefaultStopwordsAllFields()
    {
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader);
        TokenStream protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        AssertTokenStreamContents(protectedTokenStream, new string[0]); // Default stop word filtering will remove boring
        protectedAnalyzer.Dispose();
    }

    public virtual void TestStopwordsAllFieldsMaxPercentDocs()
    {
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, 1F / 2F);
        TokenStream protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        // A filter on terms in > one half of docs remove boring
        AssertTokenStreamContents(protectedTokenStream, new string[0]);
        protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "vaguelyboring");
        // A filter on terms in > half of docs should not remove vaguelyBoring
        AssertTokenStreamContents(protectedTokenStream, new string[] { "vaguelyboring" });
        protectedAnalyzer.Dispose();
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, 1F / 4F);
        protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "vaguelyboring");
        // A filter on terms in > quarter of docs should remove vaguelyBoring
        AssertTokenStreamContents(protectedTokenStream, new string[0]);
        protectedAnalyzer.Dispose();
    }

    public virtual void TestStopwordsPerFieldMaxPercentDocs()
    {
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, DummyArrays.AsList("variedField"), 1F / 2F);
        TokenStream protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        // A filter on one Field should not affect queries on another
        AssertTokenStreamContents(protectedTokenStream, new string[] { "boring" });
        protectedAnalyzer.Dispose();
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, DummyArrays.AsList("variedField", "repetitiveField"), 1F / 2F);
        protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        // A filter on the right Field should affect queries on it
        AssertTokenStreamContents(protectedTokenStream, new string[0]);
        protectedAnalyzer.Dispose();
    }

    public virtual void TestStopwordsPerFieldMaxDocFreq()
    {
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, DummyArrays.AsList("repetitiveField"), 10);
        int numStopWords = protectedAnalyzer.GetStopWords("repetitiveField").Length;
        AssertTrue("Should have identified stop words", numStopWords > 0);
        protectedAnalyzer.Dispose();
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, DummyArrays.AsList("repetitiveField", "variedField"), 10);
        int numNewStopWords = protectedAnalyzer.GetStopWords("repetitiveField").Length + protectedAnalyzer.GetStopWords("variedField").Length;
        AssertTrue("Should have identified more stop words", numNewStopWords > numStopWords);
        protectedAnalyzer.Dispose();
    }

    public virtual void TestNoFieldNamePollution()
    {
        protectedAnalyzer = new QueryAutoStopWordAnalyzer(appAnalyzer, reader, DummyArrays.AsList("repetitiveField"), 10);
        TokenStream protectedTokenStream = protectedAnalyzer.TokenStream("repetitiveField", "boring");
        // Check filter set up OK
        AssertTokenStreamContents(protectedTokenStream, new string[0]);
        protectedTokenStream = protectedAnalyzer.TokenStream("variedField", "boring");
        // Filter should not prevent stopwords in one field being used in another
        AssertTokenStreamContents(protectedTokenStream, new string[] { "boring" });
        protectedAnalyzer.Dispose();
    }

    public virtual void TestTokenStream()
    {
        QueryAutoStopWordAnalyzer a = new QueryAutoStopWordAnalyzer(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false), reader, 10);
        TokenStream ts = a.TokenStream("repetitiveField", "this boring");
        AssertTokenStreamContents(ts, new string[] { "this" });
        a.Dispose();
    }
}
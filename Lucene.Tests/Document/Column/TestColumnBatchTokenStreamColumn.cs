using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Analysis;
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

namespace Lucene.Document.Column;
public class TestColumnBatchTokenStreamColumn : LuceneTestCase
{
    private static FieldType InvertedType()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        type.SetTokenized(true);
        type.Freeze();
        return type;
    }

    private static TokenStream Canned(params string[] terms)
    {
        Token[] tokens = new Token[terms.Length];
        int offset = 0;
        for (int i = 0; i < terms.Length; i++)
        {
            tokens[i] = new Token(terms[i], offset, offset + terms[i].Length);
            offset += terms[i].Length + 1;
        }

        int finalOffset = terms.Length == 0 ? 0 : tokens[terms.Length - 1].EndOffset();
        return new CannedTokenStream(0, finalOffset, tokens);
    }

    private static IList<int> Positions(LeafReader leaf, string field, string term)
    {
        IList<int> all = new List<int>();
        Terms terms = leaf.Terms(field);
        if (terms == null)
        {
            return all;
        }

        Lucene.Index.TermsEnum te = terms.GetEnumerator();
        if (te.SeekExact(new BytesRef(term)) == false)
        {
            return all;
        }

        PostingsEnum pe = te.Postings(null, PostingsEnum.POSITIONS);
        int doc;
        while ((doc = pe.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            int freq = pe.Freq();
            for (int i = 0; i < freq; i++)
            {
                all.Add(doc * 1000 + pe.NextPosition());
            }
        }

        return all;
    }

    public virtual void TestTokenStreamInversion()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int[] docIds = new[]
        {
            0,
            1
        };
        TokenStream[] streams = new[]
        {
            Canned("quick", "brown", "fox"),
            Canned("lazy", "brown", "dog")
        };
        w.AddBatch(SimpleBatch(2, new ArrayTokenStreamColumn("body", InvertedType(), docIds, streams)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(new TermQuery(new Term("body", "brown"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "quick"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "dog"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("body", "missing"))));
        // Positions are honored: "quick brown" matches doc 0, "brown quick" does not.
        AssertEquals(1, s.Count(new PhraseQuery("body", "quick", "brown")));
        AssertEquals(0, s.Count(new PhraseQuery("body", "brown", "quick")));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// The inverted postings must be identical to adding the same token stream via addDocument.
    /// </summary>
    public virtual void TestParityWithAddDocument()
    {
        string[][] docs = new[]
        {
            new[]
            {
                "the",
                "quick",
                "brown",
                "fox"
            },
            new[]
            {
                "a",
                "lazy",
                "brown",
                "dog"
            }
        };
        Lucene.Store.Directory batchDir = NewDirectory();
        Lucene.Index.IndexWriter bw = new Lucene.Index.IndexWriter(batchDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        TokenStream[] streams = new[]
        {
            Canned(docs[0]),
            Canned(docs[1])
        };
        bw.AddBatch(SimpleBatch(2, new ArrayTokenStreamColumn("body", InvertedType(), new int[] { 0, 1 }, streams)));
        Lucene.Index.DirectoryReader br = DirectoryReader.Open(bw);
        LeafReader batchLeaf = GetOnlyLeafReader(br);
        Lucene.Store.Directory docDir = NewDirectory();
        Lucene.Index.IndexWriter dw = new Lucene.Index.IndexWriter(docDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        foreach (string[] doc in docs)
        {
            Lucene.Document.Document d = new Lucene.Document.Document();
            d.Add(new Lucene.Document.Field("body", Canned(doc), InvertedType()));
            dw.AddDocument(d);
        }

        Lucene.Index.DirectoryReader dr = DirectoryReader.Open(dw);
        LeafReader docLeaf = GetOnlyLeafReader(dr);
        foreach (string term in new string[]
        {
            "the",
            "quick",
            "brown",
            "fox",
            "a",
            "lazy",
            "dog"
        }

        )
        {
            AssertEquals("positions mismatch for term " + term, Positions(docLeaf, "body", term), Positions(batchLeaf, "body", term));
        }

        br.Dispose();
        bw.Dispose();
        batchDir.Dispose();
        dr.Dispose();
        dw.Dispose();
        docDir.Dispose();
    }

    public virtual void TestMultiValuedAccumulatesFreq()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // Doc 0 has two values (repeated batch doc-id), doc 1 has one value.
        int[] docIds = new[]
        {
            0,
            0,
            1
        };
        TokenStream[] streams = new[]
        {
            Canned("brown", "fox"),
            Canned("brown", "dog"),
            Canned("red", "cat")
        };
        w.AddBatch(SimpleBatch(2, new ArrayTokenStreamColumn("body", InvertedType(), docIds, streams)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // "brown" appears once in each of doc 0's two values → freq 2 in doc 0.
        Lucene.Index.TermsEnum te = leaf.Terms("body").GetEnumerator();
        AssertTrue(te.SeekExact(new BytesRef("brown")));
        PostingsEnum pe = te.Postings(null, PostingsEnum.FREQS);
        AssertEquals(0, pe.NextDoc());
        AssertEquals(2, pe.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, pe.NextDoc());
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "fox"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "cat"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedBatchKeepsOtherColumnsColumnar()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        TokenStream[] streams = new[]
        {
            Canned("hello", "world"),
            Canned("goodbye", "world")
        };
        w.AddBatch(SimpleBatch(2, new ArrayTokenStreamColumn("body", InvertedType(), new int[] { 0, 1 }, streams), new ArrayLongColumn("num", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 10, 20 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(new TermQuery(new Term("body", "world"))));
        NumericDocValues dv = leaf.GetNumericDocValues("num");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(10, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(20, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestConstructorRejectsNonIndexed()
    {
        FieldType type = new FieldType();
        type.SetTokenized(true);
        type.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => new ArrayTokenStreamColumn("body", type, new int[] { 0 }, new TokenStream[] { Canned("x") })));
    }

    public virtual void TestConstructorRejectsNonTokenized()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        type.SetTokenized(false);
        type.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => new ArrayTokenStreamColumn("body", type, new int[] { 0 }, new TokenStream[] { Canned("x") })));
    }

    public virtual void TestRejectsStored()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        type.SetTokenized(true);
        type.SetStored(true);
        type.Freeze();
        AssertAddBatchRejected(type);
    }

    public virtual void TestRejectsDocValues()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        type.SetTokenized(true);
        type.SetDocValuesType(DocValuesType.SORTED);
        type.Freeze();
        AssertAddBatchRejected(type);
    }

    public virtual void TestRejectsPoints()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        type.SetTokenized(true);
        type.SetDimensions(1, sizeof(int));
        type.Freeze();
        AssertAddBatchRejected(type);
    }

    private void AssertAddBatchRejected(FieldType type)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayTokenStreamColumn("body", type, new int[] { 0 }, new TokenStream[] { Canned("x") })))));
        w.Dispose();
        dir.Dispose();
    }
}
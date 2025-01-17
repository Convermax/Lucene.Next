using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Search;
public class TestPositionIncrement : LuceneTestCase
{
    internal static readonly bool VERBOSE = false;
    public virtual void TestSetPosition()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store, analyzer);
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewTextField("field", "bogus", Field.Store.YES));
        writer.AddDocument(d);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        PostingsEnum pos = MultiTerms.GetTermPostingsEnum(searcher.GetIndexReader(), "field", new BytesRef("1"));
        pos.NextDoc();
        // first token should be at position 0
        AssertEquals(0, pos.NextPosition());
        pos = MultiTerms.GetTermPostingsEnum(searcher.GetIndexReader(), "field", new BytesRef("2"));
        pos.NextDoc();
        // second token should be at position 2
        AssertEquals(2, pos.NextPosition());
        PhraseQuery q;
        ScoreDoc[] hits;
        q = new PhraseQuery("field", "1", "2");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // same as previous, using the builder with implicit positions
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "1"));
        builder.Add(new Term("field", "2"));
        q = builder.Build();
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // same as previous, just specify positions explicitly.
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "1"), 0);
        builder.Add(new Term("field", "2"), 1);
        q = builder.Build();
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // specifying correct positions should find the phrase.
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "1"), 0);
        builder.Add(new Term("field", "2"), 2);
        q = builder.Build();
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "2", "3");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "3", "4");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // phrase query would find it when correct positions are specified.
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "3"), 0);
        builder.Add(new Term("field", "4"), 0);
        q = builder.Build();
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        // phrase query should fail for non existing searched term
        // even if there exist another searched terms in the same searched position.
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "3"), 0);
        builder.Add(new Term("field", "9"), 0);
        q = builder.Build();
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // multi-phrase query should succeed for non existing searched term
        // because there exist another searched terms in the same searched position.
        MultiPhraseQuery.Builder mqb = new MultiPhraseQuery.Builder();
        mqb.Add(new Term[] { new Term("field", "3"), new Term("field", "9") }, 0);
        hits = searcher.Search(mqb.Build(), 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "2", "4");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "3", "5");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "4", "5");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        q = new PhraseQuery("field", "2", "5");
        hits = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        reader.Dispose();
        store.Dispose();
    }

    private sealed class AnonymousTokenizer : Tokenizer
    {
        // TODO: use CannedTokenStream
        private readonly string[] TOKENS = new[]
        {
            "1",
            "2",
            "3",
            "4",
            "5"
        };
        private readonly int[] INCREMENTS = new[]
        {
            1,
            2,
            1,
            0,
            1
        };
        private int i = 0;
        internal PositionIncrementAttribute posIncrAtt;
        internal CharTermAttribute termAtt;
        internal OffsetAttribute offsetAtt;

        public AnonymousTokenizer()
        {
            posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        public override bool IncrementToken()
        {
            if (i == TOKENS.Length)
                return false;
            ClearAttributes();
            termAtt.Append(TOKENS[i]);
            offsetAtt.SetOffset(i, i);
            posIncrAtt.SetPositionIncrement(INCREMENTS[i]);
            i++;
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            this.i = 0;
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new AnonymousTokenizer());
        }
    }
}